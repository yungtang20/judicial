using Judicial3.Ai;
using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Ai.Tests;

/// <summary>
/// 政策核心：核准必須明列用途／供應商／資料類別，且本次出站的宣告範圍全部落在其內才放行；
/// 未知授權一律保守 Block（SEC-T02、PRIV-002、PRIV-006）。
/// </summary>
public sealed class PolicyTests
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    private static SanitizedPayload SyntheticPayload()
    {
        var p = new Pseudonymizer(Guid.NewGuid());
        return p.Sanitize("虛構測試案情", []);
    }

    private static EgressScope Scope(
        string purpose = EgressDataClasses.Analysis,
        string provider = EgressProviders.Gemini,
        params string[] dataClasses) =>
        new(purpose, provider, new HashSet<string>(dataClasses, StringComparer.Ordinal));

    /// <summary>欄位齊全、未過期、範圍明列的核准（T01 合法核准態）。</summary>
    private static ApprovalBaseline Formal(
        DateOnly expiresOn,
        IEnumerable<string> dataClasses,
        IEnumerable<string> purposes,
        IEnumerable<string> providers) => new(
        "核准-001", "主管", new HashSet<string>(dataClasses, StringComparer.Ordinal), "v1", "hash", expiresOn, "日誌一年")
    {
        AllowedPurposes = new HashSet<string>(purposes, StringComparer.Ordinal),
        AllowedProviders = new HashSet<string>(providers, StringComparer.Ordinal),
    };

    [Fact]
    public void SyntheticWorkNeedsNoApproval()
    {
        var payload = SyntheticPayload();
        Assert.Equal(PolicyDecision.AllowSynthetic, PolicyEngine.Decide(null, true, payload, Today, Scope(dataClasses: "案情")));
    }

    [Fact]
    public void SyntheticStanceStillRequiresAnAllowlistedTestProvider()
    {
        // 虛構立場不得成為未知供應商的旁路（PRIV-006：測試另有限定 Provider 白名單）。
        var payload = SyntheticPayload();
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(null, true, payload, Today, Scope(provider: "SomeOtherProvider", dataClasses: "案情")));
        // 已實作的兩個測試 adapter 都在白名單內。
        Assert.Equal(PolicyDecision.AllowSynthetic, PolicyEngine.Decide(null, true, payload, Today, Scope(provider: EgressProviders.Nvidia, dataClasses: "案情")));
    }

    [Fact]
    public void SyntheticStanceRejectsUnknownPurpose()
    {
        var decision = PolicyEngine.Decide(null, true, SyntheticPayload(), Today,
            Scope(purpose: "unknown", dataClasses: "案情"));
        Assert.Equal(PolicyDecision.Block, decision);
    }

    [Fact]
    public void EmptyPayloadIsBlocked()
    {
        var empty = new Pseudonymizer(Guid.NewGuid()).Sanitize("", []);
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(null, true, empty, Today, Scope(dataClasses: "案情")));
    }

    [Fact]
    public void RealCaseWithoutBaselineIsBlocked()
    {
        var payload = SyntheticPayload();
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(null, false, payload, Today, Scope(dataClasses: "案情")));
    }

    [Fact]
    public void ExpiredBaselineIsBlocked()
    {
        var expired = Formal(Today.AddDays(-1), ["姓名"], [EgressDataClasses.Analysis], [EgressProviders.Gemini]);
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(expired, false, SyntheticPayload(), Today, Scope(dataClasses: "姓名")));

        var valid = expired with { ExpiresOn = Today.AddDays(30) };
        Assert.Equal(PolicyDecision.AllowApproved, PolicyEngine.Decide(valid, false, SyntheticPayload(), Today, Scope(dataClasses: "姓名")));
    }

    [Fact]
    public void PendingFieldsPassGateAndAreDisclosed()
    {
        // SEC-DEC-20261114-01：文號／條款雜湊待補（FormalPendingFields）不再單獨硬擋；
        // 缺件改在逐次預覽揭露，出站由一次性確認票據與範圍核對把關。
        var pending = ApprovalBaseline.AgencyApprovedSkeleton(
            Today.AddDays(30),
            new HashSet<string> { "姓名" },
            new HashSet<string> { EgressDataClasses.Analysis },
            new HashSet<string> { EgressProviders.Gemini });
        Assert.Equal(PolicyDecision.AllowApproved, PolicyEngine.Decide(pending, false, SyntheticPayload(), Today, Scope(dataClasses: "姓名")));
        Assert.NotEmpty(pending.MissingFields); // 供 EgressPreview.PendingApprovalFields 揭露
    }

    [Fact]
    public void EmptyAllowedClassIsBlocked()
    {
        var emptyClass = Formal(Today.AddDays(30), [], [EgressDataClasses.Analysis], [EgressProviders.Gemini]);
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(emptyClass, false, SyntheticPayload(), Today, Scope(dataClasses: "姓名")));
        // 待補欄位＋無允許類別仍 Block（空類別本身就是硬閘）
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(ApprovalBaseline.AgencyApprovedSkeleton(Today.AddDays(30)), false, SyntheticPayload(), Today, Scope(dataClasses: "姓名")));
    }

    [Fact]
    public void ApprovalWithoutPurposesOrProvidersIsBlocked()
    {
        // 核准只填了資料類別：用途與供應商未知 → 保守阻擋（不因為類別非空就放行）。
        var noScope = Formal(Today.AddDays(30), ["姓名"], [], []);
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(noScope, false, SyntheticPayload(), Today, Scope(dataClasses: "姓名")));
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(noScope with { AllowedPurposes = new HashSet<string> { EgressDataClasses.Analysis } }, false, SyntheticPayload(), Today, Scope(dataClasses: "姓名")));
    }

    [Fact]
    public void PurposeOutsideApprovedScopeIsBlocked()
    {
        var questionsOnly = Formal(Today.AddDays(30), ["姓名"], [EgressDataClasses.Questions], [EgressProviders.Gemini]);
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(questionsOnly, false, SyntheticPayload(), Today, Scope(purpose: EgressDataClasses.Analysis, dataClasses: "姓名")));
        Assert.Equal(PolicyDecision.AllowApproved, PolicyEngine.Decide(questionsOnly, false, SyntheticPayload(), Today, Scope(purpose: EgressDataClasses.Questions, dataClasses: "姓名")));
    }

    [Fact]
    public void ProviderOutsideApprovedScopeIsBlocked()
    {
        // SECURITY §2：不得默認 NVIDIA 也獲授權。
        var geminiOnly = Formal(Today.AddDays(30), ["姓名"], [EgressDataClasses.Analysis], [EgressProviders.Gemini]);
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(geminiOnly, false, SyntheticPayload(), Today, Scope(provider: EgressProviders.Nvidia, dataClasses: "姓名")));
    }

    [Fact]
    public void UndeclaredOrOutOfScopeDataClassesAreBlocked()
    {
        var approved = Formal(Today.AddDays(30), ["姓名"], [EgressDataClasses.Analysis], [EgressProviders.Gemini]);
        // 未宣告分類＝分類未知
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(approved, false, SyntheticPayload(), Today, Scope()));
        // 宣告了核准範圍外的分類
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(approved, false, SyntheticPayload(), Today, Scope(dataClasses: ["姓名", "病歷"])));
        // 全部落在核准範圍內
        Assert.Equal(PolicyDecision.AllowApproved, PolicyEngine.Decide(approved, false, SyntheticPayload(), Today, Scope(dataClasses: "姓名")));
    }

    [Fact]
    public void BlockReasonsAreClassifiedAndCarryNoPayloadText()
    {
        var approved = Formal(Today.AddDays(30), ["姓名"], [EgressDataClasses.Analysis], [EgressProviders.Gemini]);
        var plaintext = new Pseudonymizer(Guid.NewGuid()).Sanitize("李小明轉帳給王大明", []);

        PolicyOutcome providerOutside = PolicyEngine.Evaluate(approved, false, plaintext, Today, Scope(provider: EgressProviders.Nvidia, dataClasses: "姓名"));
        Assert.Equal(PolicyDecision.Block, providerOutside.Decision);
        Assert.Contains(EgressProviders.Nvidia, providerOutside.Reason);
        Assert.DoesNotContain("李小明", providerOutside.Reason);
        Assert.DoesNotContain("王大明", providerOutside.Reason);
    }
}
