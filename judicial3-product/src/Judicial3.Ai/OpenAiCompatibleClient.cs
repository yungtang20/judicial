using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Judicial3.Privacy;

namespace Judicial3.Ai;

/// <summary>OpenAI 相容 chat-completions 實作；各 Provider 只能以固定 host 白名單建立。</summary>
public abstract class OpenAiCompatibleClient : IAiClient
{
    private readonly HttpClient http;
    private readonly Func<string> apiKeyProvider;
    private readonly string endpoint;

    private protected OpenAiCompatibleClient(
        HttpClient http,
        Func<string> apiKeyProvider,
        string providerName,
        string defaultEndpoint,
        string allowedHost,
        string? endpoint)
    {
        this.http = http ?? throw new ArgumentNullException(nameof(http));
        this.apiKeyProvider = apiKeyProvider ?? throw new ArgumentNullException(nameof(apiKeyProvider));
        ProviderName = providerName;
        this.endpoint = string.IsNullOrWhiteSpace(endpoint) ? defaultEndpoint : endpoint;
        if (!string.Equals(new Uri(this.endpoint).Host, allowedHost, StringComparison.OrdinalIgnoreCase))
            throw new AiUnavailableException("Refusing non-allowlisted endpoint.");
    }

    public string ProviderName { get; }

    public Task<AiResult> GenerateAnalysisAsync(
        string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken) =>
        SendAsync(model, payload, systemPrompt, cancellationToken, "analysis");

    public Task<AiResult> GenerateQuestionsAsync(
        string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken) =>
        SendAsync(model, payload, systemPrompt, cancellationToken, "questions");

    private async Task<AiResult> SendAsync(
        string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken, string operation)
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
            temperature = 0,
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
        catch (HttpRequestException) { throw new AiUnavailableException($"{ProviderName} request failed."); }
        catch (TaskCanceledException) { throw new AiUnavailableException($"{ProviderName} request timed out or was cancelled."); }
        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw new AiUnavailableException(
                    $"{ProviderName} returned HTTP {(int)response.StatusCode}; no content was retried or substituted.",
                    (int)response.StatusCode);
            string body = await response.Content.ReadAsStringAsync(cancellationToken);
            string? draft = ExtractText(body);
            if (draft is null) throw new AiResponseInvalidException("Response contained no message content.");
            if (operation == "analysis")
            {
                draft = NormalizeAnalysisDraft(draft);
                try { AnalysisContract.Validate(draft, payload.Text); }
                catch
                {
                    LogInvalidDraftForSyntheticDiagnostics(draft, payload.Text);
                    throw;
                }
            }
            return new AiResult(draft, model, inputHash,
                Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(draft))), null, null);
        }
    }

    private static void LogInvalidDraftForSyntheticDiagnostics(string draft, string sanitizedInput)
    {
        string? path = Environment.GetEnvironmentVariable("JUDICIAL3_E2E_AI_INVALID_DRAFT_PATH");
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            string? directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(path, draft);
            string? inputPath = Environment.GetEnvironmentVariable("JUDICIAL3_E2E_AI_INVALID_INPUT_PATH");
            if (!string.IsNullOrWhiteSpace(inputPath))
            {
                string? inputDirectory = Path.GetDirectoryName(inputPath);
                if (!string.IsNullOrEmpty(inputDirectory)) Directory.CreateDirectory(inputDirectory);
                File.WriteAllText(inputPath, sanitizedInput);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 診斷寫入失敗不得掩蓋原本的拒收例外。
        }
    }

    private static string NormalizeAnalysisDraft(string draft)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(draft); }
        catch (JsonException) { return draft; }
        if (root?["candidates"] is not JsonArray candidates) return draft;
        foreach (JsonNode? candidate in candidates)
        {
            if (candidate?["elements"] is not JsonArray elements) continue;
            foreach (JsonNode? element in elements)
            {
                if (element?["basisQuotes"] is JsonValue value && value.TryGetValue(out string? quote))
                    element["basisQuotes"] = new JsonArray(quote);
                if (element?["legalArticleKey"] is JsonValue articleValue &&
                    articleValue.TryGetValue(out string? articleKey) && string.IsNullOrWhiteSpace(articleKey))
                    element.AsObject().Remove("legalArticleKey");
            }
        }
        return root.ToJsonString();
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
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException) { return false; }
    }
}
