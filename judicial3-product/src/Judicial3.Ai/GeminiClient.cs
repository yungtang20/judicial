using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Judicial3.Privacy;

namespace Judicial3.Ai;

// I-02：client 型別僅組裝層（Composition）與 Ai 測試可建構（InternalsVisibleTo），
// 不得在 Gateway 外直接 new 繞過政策與一次性票據管線。
internal sealed class GeminiClient : IAiClient
{
    private const string EndpointTemplate = "https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent";
    private static readonly string[] AllowedHosts = ["generativelanguage.googleapis.com"];
    private readonly HttpClient http;
    private readonly Func<string> apiKeyProvider;

    internal GeminiClient(HttpClient http, Func<string> apiKeyProvider)
    {
        this.http = http ?? throw new ArgumentNullException(nameof(http));
        this.apiKeyProvider = apiKeyProvider ?? throw new ArgumentNullException(nameof(apiKeyProvider));
    }

    /// <summary>核准範圍與逐次確認比對用的供應商識別（<see cref="EgressProviders"/>）。</summary>
    public string ProviderName => EgressProviders.Gemini;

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
        if (!System.Text.RegularExpressions.Regex.IsMatch(model, "^[A-Za-z0-9._-]+$"))
            throw new ArgumentException("Invalid model name.", nameof(model));
        ArgumentNullException.ThrowIfNull(payload);
        ArgumentException.ThrowIfNullOrWhiteSpace(systemPrompt);

        string apiKey = apiKeyProvider();
        if (string.IsNullOrEmpty(apiKey)) throw new AiUnavailableException("API key is not configured.");

        string url = string.Format(EndpointTemplate, Uri.EscapeDataString(model));
        if (!AllowedHosts.Contains(new Uri(url).Host, StringComparer.OrdinalIgnoreCase))
            throw new AiUnavailableException("Refusing non-allowlisted endpoint.");

        string inputHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload.Text)));
        string requestJson = JsonSerializer.Serialize(new
        {
            systemInstruction = new { parts = new[] { new { text = systemPrompt } } },
            contents = new[] { new { parts = new[] { new { text = payload.Text } } } },
            generationConfig = new { responseMimeType = "application/json" }
        });
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add("x-goog-api-key", apiKey);
        request.Content = new StringContent(requestJson, Encoding.UTF8, "application/json");
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException) { throw new AiUnavailableException("Gemini request failed."); }
        catch (TaskCanceledException) { throw new AiUnavailableException("Gemini request timed out or was cancelled."); }
        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw new AiUnavailableException($"Gemini returned HTTP {(int)response.StatusCode}; no content was retried or substituted.", (int)response.StatusCode);
            string body = await response.Content.ReadAsStringAsync(cancellationToken);
            string? draft = ExtractText(body);
            if (draft is null) throw new AiResponseInvalidException("Response contained no candidate text.");
            if (operation == "analysis") AnalysisContract.Validate(draft, payload.Text);
            return new AiResult(draft, model, inputHash, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(draft))), null, null);
        }
    }

    private static string? ExtractText(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var candidates = document.RootElement.GetProperty("candidates");
            if (candidates.GetArrayLength() == 0) return null;
            var parts = candidates[0].GetProperty("content").GetProperty("parts");
            foreach (var part in parts.EnumerateArray())
                if (part.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                    return text.GetString();
            return null;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new AiResponseInvalidException("Response envelope is malformed.");
        }
    }
}
