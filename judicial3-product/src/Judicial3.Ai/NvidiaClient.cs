namespace Judicial3.Ai;

/// <summary>NVIDIA OpenAI 相容 adapter；僅允許 integrate.api.nvidia.com。</summary>
public sealed class NvidiaClient : OpenAiCompatibleClient
{
    public const string DefaultEndpoint = "https://integrate.api.nvidia.com/v1/chat/completions";

    public NvidiaClient(HttpClient http, Func<string> apiKeyProvider, string? endpoint = null)
        : base(http, apiKeyProvider, EgressProviders.Nvidia, DefaultEndpoint, "integrate.api.nvidia.com", endpoint)
    {
    }
}
