using Judicial3.Ai;
using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Ai.Tests;

// Q3/Q4 決定的 seam：PrivacyGateway 是假名化與出站政策的唯一執行邊界。
// 建構後所有出站載荷都由它產出；未核准或範圍不符時 CheckPolicy 回 Block 而非例外。
public sealed class PrivacyGatewayTests
{
    private const string CaseText = "李小明於 2026-01-01 轉帳給王大明 500 元。";

    private static readonly ParticipantHint[] Hints =
    [
        new("李小明", "Victim", Guid.NewGuid()),
        new("王大明", "Suspect", Guid.NewGuid()),
    ];

    [Fact]
    public void T02SameNameClaimedByTwoParticipantsIsFailClosed()
    {
        var gateway = Gateway();
        var hints = new[]
        {
            new ParticipantHint("李小明", "Victim", Guid.NewGuid()),
            new ParticipantHint("李小明", "Suspect", Guid.NewGuid()),
        };
        // 同一位置被兩個不同參與者身分宣稱 → 拒合併（T02）
        Assert.Throws<PseudonymizationException>(() => gateway.BuildPayload("李小明報案", hints));
    }

    [Fact]
    public void T02SamePersonMultipleOccurrencesKeepOneToken()
    {
        var gateway = Gateway();
        var hints = new[] { new ParticipantHint("李小明", "Victim", Guid.NewGuid()) };
        var (payload, context) = gateway.BuildPayload("李小明報案，李小明到場。", hints);
        string token = context.Mapping.Values.Single().Token; // 含 [P-… ] 括號
        Assert.Equal(2, payload.Text.Split(token).Length - 1); // 兩次出現同一記號
        Assert.Equal("李小明報案，李小明到場。", gateway.Restore(payload.Text, context));
    }

    private static PrivacyGateway Gateway(ApprovalBaseline? baseline = null) =>
        new(Guid.NewGuid(), baseline);

    /// <summary>核准完整、欄位齊全、未過期、範圍明列的 baseline（T01 合法核准態）。</summary>
    private static ApprovalBaseline FormalBaseline(DateOnly expiresOn, IReadOnlySet<string> dataClasses) =>
        new("核准-001", "主管", dataClasses, "v1", "hash", expiresOn, "日誌保留一年")
        {
            AllowedPurposes = new HashSet<string>(StringComparer.Ordinal) { EgressDataClasses.Analysis, EgressDataClasses.Questions },
            AllowedProviders = new HashSet<string>(StringComparer.Ordinal) { EgressProviders.Gemini },
        };

    private static EgressScope Scope(
        string purpose = EgressDataClasses.Analysis,
        string provider = EgressProviders.Gemini,
        params string[] dataClasses) =>
        new(purpose, provider, new HashSet<string>(dataClasses, StringComparer.Ordinal));

    private static SanitizedPayload AnyPayload() =>
        new Pseudonymizer(Guid.NewGuid()).Sanitize("測試", []);

    [Fact]
    public void T01RealCasePolicyStates()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        // ① 無核准
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(null, false, AnyPayload(), today, Scope(dataClasses: "姓名")));
        // ② 待補欄位（FormalPendingFields）＋範圍明列：核准已生效，缺件改在預覽揭露（SEC-DEC-20261114-01）
        var pending = ApprovalBaseline.AgencyApprovedSkeleton(
            today.AddDays(30),
            new HashSet<string> { "姓名" },
            new HashSet<string> { EgressDataClasses.Analysis, EgressDataClasses.Questions },
            new HashSet<string> { EgressProviders.Gemini });
        Assert.Equal(PolicyDecision.AllowApproved, PolicyEngine.Decide(pending, false, AnyPayload(), today, Scope(dataClasses: "姓名")));
        Assert.NotEmpty(pending.MissingFields);
        // ③ 核准完整但無允許資料類別
        var emptyClass = FormalBaseline(today.AddDays(30), new HashSet<string>(StringComparer.Ordinal));
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(emptyClass, false, AnyPayload(), today, Scope(dataClasses: "姓名")));
        // ④ 正式核准（欄位齊全＋範圍明列＋未過期）
        var formal = FormalBaseline(today.AddDays(30), new HashSet<string> { "姓名", "案情" });
        Assert.Equal(PolicyDecision.AllowApproved, PolicyEngine.Decide(formal, false, AnyPayload(), today, Scope(dataClasses: ["姓名", "案情"])));
        // ⑤ 過期（即使欄位齊全）
        var expired = FormalBaseline(today.AddDays(-1), new HashSet<string> { "姓名" });
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(expired, false, AnyPayload(), today, Scope(dataClasses: "姓名")));
    }

    [Fact]
    public void BuildPayloadPseudonymizesAllParticipants()
    {
        var gateway = Gateway();
        var (payload, context) = gateway.BuildPayload(CaseText, Hints);
        Assert.Contains("李小明".Length > 0 ? "[P-" : "", payload.Text);
        Assert.DoesNotContain("李小明", payload.Text);
        Assert.DoesNotContain("王大明", payload.Text);
        Assert.Equal(2, context.Mapping.Count);
        Assert.Equal(CaseText, gateway.Restore(payload.Text, context));
    }

    [Fact]
    public void BuildPayloadOutboundPayloadCarriesNoPersonalData()
    {
        var gateway = Gateway();
        var (payload, context) = gateway.BuildPayload(CaseText, Hints);
        string json = System.Text.Json.JsonSerializer.Serialize(payload);
        Assert.DoesNotContain("李小明", json);
        Assert.DoesNotContain("王大明", json);
        Assert.Contains("[P-", json); // 假名記號可出
        Assert.DoesNotContain("CaseId", json, System.StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Original", json, System.StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CheckPolicyAllowsSyntheticWithoutBaseline()
    {
        var gateway = Gateway();
        var (payload, _) = gateway.BuildPayload(CaseText, Hints);
        Assert.Equal(PolicyDecision.AllowSynthetic, gateway.CheckPolicy(payload, Scope(dataClasses: ["姓名", "案情"]), isSynthetic: true));
    }

    [Fact]
    public void CheckPolicyBlocksRealCaseWithoutBaseline()
    {
        var gateway = Gateway(); // baseline = null
        var (payload, _) = gateway.BuildPayload(CaseText, Hints);
        Assert.Equal(PolicyDecision.Block, gateway.CheckPolicy(payload, Scope(dataClasses: ["姓名", "案情"]), isSynthetic: false));
    }

    [Fact]
    public void CheckPolicyAllowsRealCaseWithFormalBaseline()
    {
        var baseline = FormalBaseline(DateOnly.FromDateTime(DateTime.Today.AddDays(30)), new HashSet<string> { "姓名" });
        var gateway = Gateway(baseline);
        var (payload, _) = gateway.BuildPayload(CaseText, Hints);
        Assert.Equal(PolicyDecision.AllowApproved, gateway.CheckPolicy(payload, Scope(dataClasses: "姓名"), isSynthetic: false));
    }

    [Fact]
    public void CheckPolicyBlocksExpiredBaseline()
    {
        var baseline = FormalBaseline(DateOnly.FromDateTime(DateTime.Today.AddDays(-1)), new HashSet<string> { "姓名" });
        var gateway = Gateway(baseline);
        var (payload, _) = gateway.BuildPayload(CaseText, Hints);
        Assert.Equal(PolicyDecision.Block, gateway.CheckPolicy(payload, Scope(dataClasses: "姓名"), isSynthetic: false));
    }

    [Fact]
    public void CheckPolicyBlocksScopeOutsideApproval()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var baseline = FormalBaseline(today.AddDays(30), new HashSet<string> { "姓名" });
        var gateway = Gateway(baseline);
        var (payload, _) = gateway.BuildPayload(CaseText, Hints);

        // 供應商錯配（SECURITY §2：不得默認 NVIDIA 也獲授權）
        Assert.Equal(PolicyDecision.Block, gateway.CheckPolicy(payload, Scope(provider: EgressProviders.Nvidia, dataClasses: "姓名"), isSynthetic: false));
        // 用途不在核准範圍
        Assert.Equal(PolicyDecision.Block, gateway.CheckPolicy(payload, Scope(purpose: "export", dataClasses: "姓名"), isSynthetic: false));
        // 分類未知／超出核准範圍
        Assert.Equal(PolicyDecision.Block, gateway.CheckPolicy(payload, Scope(dataClasses: "病歷"), isSynthetic: false));
        Assert.Equal(PolicyDecision.Block, gateway.CheckPolicy(payload, Scope(), isSynthetic: false));

        var outcome = gateway.EvaluatePolicy(payload, Scope(dataClasses: "病歷"), isSynthetic: false);
        Assert.Equal(PolicyDecision.Block, outcome.Decision);
        Assert.NotEmpty(outcome.Reason);
        Assert.DoesNotContain("李小明", outcome.Reason);
    }

    [Fact]
    public void RestoreRejectsCrossCaseContext()
    {
        var a = Gateway();
        var b = Gateway();
        var (payload, _) = b.BuildPayload("李小明報案", Hints);
        PseudonymizationContext foreign = a.BuildContext();
        Assert.Throws<UnknownTokenException>(() => b.Restore(payload.Text, foreign));
    }

    // ---- SEC-DEC-20261114-01 逐次確認：預覽 ---------------------------------

    [Fact]
    public void PrepareEgressExposesWhatWillLeaveAndThePendingFields()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        // 核准待補欄位（FormalPendingFields）＋範圍明列：可出站，但缺件與處理極限必須在預覽揭露
        var baseline = ApprovalBaseline.AgencyApprovedSkeleton(
            today.AddDays(30),
            new HashSet<string> { "姓名", "案情" },
            new HashSet<string> { EgressDataClasses.Analysis },
            new HashSet<string> { EgressProviders.Gemini });
        var gateway = Gateway(baseline);
        EgressScope scope = Scope(dataClasses: ["姓名", "案情"]);

        var (preview, payload, context) = gateway.PrepareEgress(CaseText, Hints, scope);

        Assert.Equal(payload.Text, preview.SanitizedText);
        Assert.Equal(PrivacyGateway.ComputePayloadSha256(payload.Text), preview.PayloadSha256);
        Assert.Matches("^[0-9A-F]{64}$", preview.PayloadSha256);
        Assert.Equal(PolicyDecision.AllowApproved, preview.Decision);
        Assert.Equal(baseline.MissingFields, preview.PendingApprovalFields);
        Assert.NotEmpty(preview.PendingApprovalFields);
        Assert.Equal(scope, preview.Scope);
        Assert.Equal(context.Mapping.Count, preview.Tokens.Count);
        Assert.Equal(2, preview.Tokens.Count);
        foreach (var (token, original) in preview.Tokens)
        {
            Assert.Contains(token, preview.SanitizedText);       // 記號本體會外傳
            Assert.DoesNotContain(original, preview.SanitizedText); // 原名不會外傳
        }
        Assert.Contains(preview.Tokens, t => t.Original == "李小明");
        // 不得宣稱已完成完整去識別化：未登錄識別資訊仍在自動遮蔽範圍外。
        Assert.Contains(EgressLimitations.RegisteredNamesOnly, preview.Limitations);
    }

    [Fact]
    public void PrepareEgressDecisionIsBlockedWhenScopeIsOutsideApproval()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var baseline = FormalBaseline(today.AddDays(30), new HashSet<string> { "姓名" });
        var gateway = Gateway(baseline);

        var (preview, _, _) = gateway.PrepareEgress(CaseText, Hints, Scope(provider: EgressProviders.Nvidia, dataClasses: "姓名"));

        Assert.Equal(PolicyDecision.Block, preview.Decision);
        Assert.Equal(EgressProviders.Nvidia, preview.Scope.Provider);
    }

    [Fact]
    public void PrepareEgressKeepsThePreviewedPayloadRestorable()
    {
        var gateway = Gateway();
        var (_, payload, context) = gateway.PrepareEgress(CaseText, Hints, Scope(dataClasses: "姓名"));
        Assert.Equal(CaseText, gateway.Restore(payload.Text, context));
    }

    [Fact]
    public void PrepareEgressRejectsEmptyText()
    {
        var gateway = Gateway();
        Assert.Throws<ArgumentException>(() => gateway.PrepareEgress("  ", Hints, Scope(dataClasses: "姓名")));
    }
}
