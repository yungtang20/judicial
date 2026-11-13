using Judicial3.Ai;
using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Ai.Tests;

// Q3/Q4 決定的 seam：PrivacyGateway 是假名化與出站政策的唯一執行邊界。
// 建構後所有出站載荷都由它產出；未核准時 CheckPolicy 回 Block 而非例外。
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

    /// <summary>核准完整、欄位齊全、未過期的 baseline（T01 合法核准態）。</summary>
    private static ApprovalBaseline FormalBaseline(DateOnly expiresOn, IReadOnlySet<string> dataClasses) =>
        new("核准-001", "主管", dataClasses, "v1", "hash", expiresOn, "日誌保留一年");

    private static SanitizedPayload AnyPayload() =>
        new Pseudonymizer(Guid.NewGuid()).Sanitize("測試", []);

    [Fact]
    public void T01RealCasePolicyStates()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        // ① 無核准
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(null, false, AnyPayload(), today));
        // ② 待補欄位（FormalPendingFields）＝未核准，不可出站
        var pending = ApprovalBaseline.AgencyApprovedSkeleton(today.AddDays(30));
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(pending, false, AnyPayload(), today));
        // ③ 核准完整但無允許資料類別
        var emptyClass = FormalBaseline(today.AddDays(30), new HashSet<string>(StringComparer.Ordinal));
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(emptyClass, false, AnyPayload(), today));
        // ④ 正式核准（欄位齊全＋類別非空＋未過期）
        var formal = FormalBaseline(today.AddDays(30), new HashSet<string> { "姓名", "案情" });
        Assert.Equal(PolicyDecision.AllowApproved, PolicyEngine.Decide(formal, false, AnyPayload(), today));
        // ⑤ 過期（即使欄位齊全）
        var expired = FormalBaseline(today.AddDays(-1), new HashSet<string> { "姓名" });
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(expired, false, AnyPayload(), today));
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
        Assert.Equal(PolicyDecision.AllowSynthetic, gateway.CheckPolicy(payload, isSynthetic: true));
    }

    [Fact]
    public void CheckPolicyBlocksRealCaseWithoutBaseline()
    {
        var gateway = Gateway(); // baseline = null
        var (payload, _) = gateway.BuildPayload(CaseText, Hints);
        Assert.Equal(PolicyDecision.Block, gateway.CheckPolicy(payload, isSynthetic: false));
    }

    [Fact]
    public void CheckPolicyAllowsRealCaseWithFormalBaseline()
    {
        var baseline = FormalBaseline(DateOnly.FromDateTime(DateTime.Today.AddDays(30)), new HashSet<string> { "姓名" });
        var gateway = Gateway(baseline);
        var (payload, _) = gateway.BuildPayload(CaseText, Hints);
        Assert.Equal(PolicyDecision.AllowApproved, gateway.CheckPolicy(payload, isSynthetic: false));
    }

    [Fact]
    public void CheckPolicyBlocksExpiredBaseline()
    {
        var baseline = FormalBaseline(DateOnly.FromDateTime(DateTime.Today.AddDays(-1)), new HashSet<string> { "姓名" });
        var gateway = Gateway(baseline);
        var (payload, _) = gateway.BuildPayload(CaseText, Hints);
        Assert.Equal(PolicyDecision.Block, gateway.CheckPolicy(payload, isSynthetic: false));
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
}
