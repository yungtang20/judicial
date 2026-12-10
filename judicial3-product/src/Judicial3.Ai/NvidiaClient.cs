using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Judicial3.Privacy;

namespace Judicial3.Ai;

/// <summary>
/// OpenAI 相容 chat-completions client（用於 NVIDIA integrate.api.nvidia.com）。
/// 出站 host 白名單固定，不讀取 caller 提供的任意 URL。
/// </summary>
// I-02：client 型別僅組裝層（Composition）與 Ai 測試可建構（InternalsVisibleTo）。
internal sealed class NvidiaClient : IAiClient
{
    public const string DefaultEndpoint = "https://integrate.api.nvidia.com/v1/chat/completions";
    private static readonly string[] AllowedHosts = ["integrate.api.nvidia.com"];
    private readonly HttpClient http;
    private readonly Func<string> apiKeyProvider;
    private readonly string endpoint;

    internal NvidiaClient(HttpClient http, Func<string> apiKeyProvider, string? endpoint = null)
    {
        this.http = http ?? throw new ArgumentNullException(nameof(http));
        this.apiKeyProvider = apiKeyProvider ?? throw new ArgumentNullException(nameof(apiKeyProvider));
        this.endpoint = string.IsNullOrWhiteSpace(endpoint) ? DefaultEndpoint : endpoint;
        if (!AllowedHosts.Contains(new Uri(this.endpoint).Host, StringComparer.OrdinalIgnoreCase))
            throw new AiUnavailableException("Refusing non-allowlisted endpoint.");
    }

    /// <summary>核准範圍與逐次確認比對用的供應商識別（<see cref="EgressProviders"/>）。</summary>
    public string ProviderName => EgressProviders.Nvidia;

    public async Task<AiResult> GenerateAnalysisAsync(string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken)
    {
        return await SendAsync(model, payload, systemPrompt, cancellationToken, "analysis");
    }

    public async Task<AiResult> GenerateQuestionsAsync(string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken)
    {
        return await SendAsync(model, payload, systemPrompt, cancellationToken, "questions");
    }

    private async Task<AiResult> SendAsync(string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken, string operation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        if (!System.Text.RegularExpressions.Regex.IsMatch(model, "^[A-Za-z0-9._/-]+$"))
            throw new ArgumentException("Invalid model name.", nameof(model));
        ArgumentNullException.ThrowIfNull(payload);
        ArgumentException.ThrowIfNullOrWhiteSpace(systemPrompt);

        string apiKey = apiKeyProvider();
        if (string.IsNullOrEmpty(apiKey)) throw new AiUnavailableException("API key is not configured.");

        string inputHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload.Text)));
        string requestJson = JsonSerializer.Serialize(new
        {
            model,
            messages = new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = payload.Text }
            },
            response_format = new { type = "json_object" },
            temperature = 0.2,
            // reasoning 模型（glm-5.3-flash 等）推理 token 佔用輸出預算；預設常被推理吃滿致內容為空（票 03 實測）。
            max_tokens = 8192
        });
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = new StringContent(requestJson, Encoding.UTF8, "application/json");
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException) { throw new AiUnavailableException("NVIDIA request failed."); }
        catch (TaskCanceledException) { throw new AiUnavailableException("NVIDIA request timed out or was cancelled."); }
        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw new AiUnavailableException($"NVIDIA returned HTTP {(int)response.StatusCode}; no content was retried or substituted.", (int)response.StatusCode);
            string body = await response.Content.ReadAsStringAsync(cancellationToken);
            string? draft = ExtractText(body);
            if (draft is null) throw new AiResponseInvalidException("Response contained no message content.");
            if (operation == "analysis") AnalysisContract.Validate(draft, payload.Text);
            return new AiResult(draft, model, inputHash, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(draft))), null, null);
        }
    }

    private static string? ExtractText(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var choices = document.RootElement.GetProperty("choices");
            if (choices.GetArrayLength() == 0) return null;
            string? content = choices[0].GetProperty("message").GetProperty("content").GetString();
            if (!string.IsNullOrWhiteSpace(content)) return content;
            // reasoning 模型（deepseek-v4.1 等）經 NVIDIA 回應時可能把最終答案放在 reasoning_content
            // 而 content 為空（票 03 實測；finish=stop 且 token 未耗盡）。此時取 reasoning_content
            // 中最後一個可解析的 JSON 物件——契約驗證仍會逐項把關，不會放行壞輸出。
            if (choices[0].GetProperty("message").TryGetProperty("reasoning_content", out var reasoning))
            {
                string? reasoningText = reasoning.GetString();
                if (!string.IsNullOrWhiteSpace(reasoningText))
                {
                    int lastStart = reasoningText.LastIndexOf('{');
                    while (lastStart >= 0)
                    {
                        string candidate = reasoningText[lastStart..];
                        if (IsBalancedJson(candidate)) return candidate;
                        lastStart = reasoningText.LastIndexOf('{', lastStart - 1);
                    }
                }
            }
            return content;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new AiResponseInvalidException("Response envelope is malformed.");
        }
    }

    private static bool IsBalancedJson(string text)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(text);
            return doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object;
        }
        catch (JsonException) { return false; }
    }
}
