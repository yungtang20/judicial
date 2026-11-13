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
        new("李小明", "Victim"),
        new("王大明", "Suspect"),
    ];

    private static PrivacyGateway Gateway(ApprovalBaseline? baseline = null) =>
        new(Guid.NewGuid(), baseline);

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
    public void CheckPolicyAllowsRealCaseWithInForceBaseline()
    {
        var baseline = ApprovalBaseline.AgencyApprovedSkeleton(DateOnly.FromDateTime(DateTime.Today.AddDays(30)));
        var gateway = Gateway(baseline);
        var (payload, _) = gateway.BuildPayload(CaseText, Hints);
        Assert.Equal(PolicyDecision.AllowApproved, gateway.CheckPolicy(payload, isSynthetic: false));
    }

    [Fact]
    public void CheckPolicyBlocksExpiredBaseline()
    {
        var baseline = ApprovalBaseline.AgencyApprovedSkeleton(DateOnly.FromDateTime(DateTime.Today.AddDays(-1)));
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
