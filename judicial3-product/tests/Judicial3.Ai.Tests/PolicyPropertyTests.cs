using FsCheck;
using FsCheck.Fluent;
using Judicial3.Ai;
using Judicial3.Privacy;
using Xunit;
using FluentGen = FsCheck.Fluent.Gen;

namespace Judicial3.Ai.Tests;

/// <summary>
/// I-03/GAP-013 政策矩陣屬性化：以獨立 oracle 重述 Evaluate 的判定順序（空載荷→未知用途→
/// synthetic(類別宣告＋白名單)→基線→過期→核准類別→用途→供應商→宣告類別→子集），
/// 覆蓋全組合而非單一範例。對應已修 Bug：748689d5（真案 fail-closed）、GAP-024 三態分離精神。
/// </summary>
public sealed class PolicyPropertyTests
{
    private static readonly DateOnly Today = new(2026, 1, 1);

    private static readonly string[] Providers =
        [EgressProviders.Gemini, EgressProviders.Nvidia, EgressProviders.LightVela, "OtherProvider"];
    private static readonly string[] Purposes =
        [EgressDataClasses.Analysis, EgressDataClasses.Questions, "unknown"];

    private static ApprovalBaseline Formal(DateOnly expiresOn, string[] classes, string[] purposes, string[] providers) => new(
        "核准-001", "主管", new HashSet<string>(classes, StringComparer.Ordinal), "v1", "hash", expiresOn, "日誌一年")
    {
        AllowedPurposes = new HashSet<string>(purposes, StringComparer.Ordinal),
        AllowedProviders = new HashSet<string>(providers, StringComparer.Ordinal),
    };

    private static HashSet<string> ScopeClasses(int kind) => kind switch
    {
        0 => [],
        1 => new HashSet<string>(StringComparer.Ordinal) { "姓名" },
        2 => new HashSet<string>(StringComparer.Ordinal) { "姓名", "病歷" },
        _ => new HashSet<string>(StringComparer.Ordinal) { "案情" },
    };

    private static ApprovalBaseline? Baseline(int kind) => kind switch
    {
        0 => null,
        1 => Formal(Today.AddDays(-1), ["姓名"], [EgressDataClasses.Analysis], [EgressProviders.Gemini]),
        2 => Formal(Today.AddDays(30), ["姓名"], [EgressDataClasses.Analysis], [EgressProviders.Gemini]),
        3 => Formal(Today.AddDays(30), [], [EgressDataClasses.Analysis], [EgressProviders.Gemini]),
        _ => Formal(Today.AddDays(30), ["姓名"], [EgressDataClasses.Questions], [EgressProviders.Gemini]),
    };

    private static PolicyDecision Oracle(
        ApprovalBaseline? baseline, bool synthetic, bool emptyPayload,
        string purpose, string provider, HashSet<string> classes)
    {
        if (emptyPayload) return PolicyDecision.Block;
        if (purpose is not (EgressDataClasses.Analysis or EgressDataClasses.Questions)) return PolicyDecision.Block;
        if (synthetic)
        {
            if (classes.Count == 0) return PolicyDecision.Block;
            return EgressProviders.SyntheticTestAllowlist.Contains(provider)
                ? PolicyDecision.AllowSynthetic : PolicyDecision.Block;
        }
        if (baseline is null) return PolicyDecision.Block;
        if (baseline.IsExpired(Today)) return PolicyDecision.Block;
        if (baseline.AllowedDataClasses.Count == 0) return PolicyDecision.Block;
        if (!baseline.AllowedPurposes.Contains(purpose)) return PolicyDecision.Block;
        if (!baseline.AllowedProviders.Contains(provider)) return PolicyDecision.Block;
        if (classes.Count == 0) return PolicyDecision.Block;
        if (!classes.IsSubsetOf(baseline.AllowedDataClasses)) return PolicyDecision.Block;
        return PolicyDecision.AllowApproved;
    }

    [Fact]
    public void PolicyMatrixMatchesOracleForAllCombinations()
    {
        var gen =
            from synthetic in FluentGen.Elements(new[] { true, false })
            from providerIdx in FluentGen.Choose(0, Providers.Length - 1)
            from purposeIdx in FluentGen.Choose(0, Purposes.Length - 1)
            from classesIdx in FluentGen.Choose(0, 3)
            from baselineKind in FluentGen.Choose(0, 4)
            from emptyPayload in FluentGen.Elements(new[] { true, false })
            select (synthetic, providerIdx, purposeIdx, classesIdx, baselineKind, emptyPayload);

        Check.QuickThrowOnFailure(Prop.ForAll(Arb.ToArbitrary(gen), data =>
        {
            var (synthetic, providerIdx, purposeIdx, classesIdx, baselineKind, emptyPayload) = data;
            string provider = Providers[providerIdx];
            string purpose = Purposes[purposeIdx];
            var classes = ScopeClasses(classesIdx);
            var baseline = Baseline(baselineKind);
            var payload = new Pseudonymizer(Guid.NewGuid()).Sanitize(emptyPayload ? "" : "虛構案情", []);
            var scope = new EgressScope(purpose, provider, classes);
            var expected = Oracle(baseline, synthetic, emptyPayload, purpose, provider, classes);
            return PolicyEngine.Decide(baseline, synthetic, payload, Today, scope) == expected;
        }));
    }
}
