using FsCheck;
using FsCheck.Fluent;
using Judicial3.Ai;
using Xunit;
using FluentGen = FsCheck.Fluent.Gen;

namespace Judicial3.Ai.Tests;

/// <summary>
/// GAP-038：環境金鑰守衛屬性化——未明確允許或命中禁用清單時恆拒絕（fail-closed），
/// 不依賴環境變數即可對純判定函數窮舉組合。
/// </summary>
public sealed class ExternalAiKeyGuardPropertyTests
{
    private static readonly string[] Providers = ["Gemini", "NVIDIA", "someone", "zhipu", "x-qwen-x"];
    private static readonly string[] Models =
        ["gemini-2.5-flash", "z-ai/glm-5", "Qwen2.5", "deepseek-chat", "nvidia/nemotron", "moonshot-k2", "fund-sha256", "yi-large"];

    [Fact]
    public void BannedTokenListPinsKnownMainlandModelFragments()
    {
        foreach (string token in new[] { "z-ai", "glm", "qwen", "deepseek", "moonshot", "zhipu", "baidu", "alibaba", "tencent", "01.ai", "yi-" })
            Assert.Contains(token, ExternalAiKeyGuard.BannedModelTokens);
    }

    [Fact]
    public void AllowanceRequiresExplicitFlagAndNoBannedHit()
    {
        var gen =
            from allow in FluentGen.Elements(new[] { true, false })
            from provider in FluentGen.Elements(Providers)
            from model in FluentGen.Elements(Models)
            select (allow, provider, model);

        Check.QuickThrowOnFailure(Prop.ForAll(Arb.ToArbitrary(gen), data =>
        {
            var (allow, provider, model) = data;
            bool bannedHit = ExternalAiKeyGuard.BannedModelTokens.Any(token =>
                model.Contains(token, StringComparison.OrdinalIgnoreCase) ||
                provider.Contains(token, StringComparison.OrdinalIgnoreCase));
            bool expected = allow && !bannedHit;
            return ExternalAiKeyGuard.IsExternalAiKeyAllowed(allow, provider, model) == expected;
        }));
    }
}
