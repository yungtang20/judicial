namespace Judicial3.Ai;

/// <summary>
/// GAP-038：E2E 工具環境金鑰守衛（自 UiHarness 抽出以利屬性測試）。
/// 只有明確允許（JUDICIAL3_E2E_AI_ALLOW_EXTERNAL=1）且模型/供應商未命中禁用清單時，
/// 才允許使用環境金鑰；未授權或命中禁用清單一律視為無 Key（NOT_RUNNABLE），避免測試工具自動外傳。
/// </summary>
public static class ExternalAiKeyGuard
{
    public const string AllowExternalEnvironmentVariable = "JUDICIAL3_E2E_AI_ALLOW_EXTERNAL";

    public static readonly string[] BannedModelTokens =
        ["z-ai", "glm", "qwen", "deepseek", "moonshot", "zhipu", "baidu", "alibaba", "tencent", "01.ai", "yi-"];

    public static bool IsExternalAiKeyAllowed(bool allowExternal, string provider, string model) =>
        allowExternal && !BannedModelTokens.Any(token =>
            model.Contains(token, StringComparison.OrdinalIgnoreCase) ||
            provider.Contains(token, StringComparison.OrdinalIgnoreCase));

    public static string? GuardExternalAiKey(string? apiKey, string provider, string model)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) return null;
        bool allowed = string.Equals(
            Environment.GetEnvironmentVariable(AllowExternalEnvironmentVariable), "1", StringComparison.Ordinal);
        if (!IsExternalAiKeyAllowed(allowed, provider, model))
        {
            Console.WriteLine("BLOCKED: 環境存在 AI Key，但未設定 JUDICIAL3_E2E_AI_ALLOW_EXTERNAL=1 或模型屬禁用清單；AI 步驟改標 NOT_RUNNABLE。");
            return null;
        }
        return apiKey;
    }
}
