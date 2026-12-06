namespace Judicial3.Ai;

/// <summary>Agnes OpenAI 相容 adapter；僅允許 apihub.agnes-ai.com。</summary>
public sealed class AgnesClient : OpenAiCompatibleClient
{
    public const string DefaultEndpoint = "https://apihub.agnes-ai.com/v1/chat/completions";

    public AgnesClient(HttpClient http, Func<string> apiKeyProvider, string? endpoint = null)
        : base(http, apiKeyProvider, EgressProviders.Agnes, DefaultEndpoint, "apihub.agnes-ai.com", endpoint)
    {
    }
}
