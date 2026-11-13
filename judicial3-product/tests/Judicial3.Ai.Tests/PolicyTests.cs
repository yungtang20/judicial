using Judicial3.Ai;
using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Ai.Tests;

public sealed class PolicyTests
{
    private static SanitizedPayload SyntheticPayload()
    {
        var p = new Pseudonymizer(Guid.NewGuid());
        return p.Sanitize("虛構測試案情", []);
    }

    [Fact]
    public void SyntheticWorkNeedsNoApproval()
    {
        var payload = SyntheticPayload();
        Assert.Equal(PolicyDecision.AllowSynthetic, PolicyEngine.Decide(null, true, payload, DateOnly.FromDateTime(DateTime.Today)));
    }

    [Fact]
    public void RealCaseWithoutBaselineIsBlocked()
    {
        var payload = SyntheticPayload();
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(null, false, payload, DateOnly.FromDateTime(DateTime.Today)));
    }

    [Fact]
    public void ExpiredBaselineIsBlocked()
    {
        var baseline = new ApprovalBaseline("核准-001", "主管", new HashSet<string> { "姓名" }, "v1", "hash", DateOnly.FromDateTime(DateTime.Today.AddDays(-1)));
        Assert.Equal(PolicyDecision.Block, PolicyEngine.Decide(baseline, false, SyntheticPayload(), DateOnly.FromDateTime(DateTime.Today)));
        var valid = baseline with { ExpiresOn = DateOnly.FromDateTime(DateTime.Today.AddDays(30)) };
        Assert.Equal(PolicyDecision.AllowApproved, PolicyEngine.Decide(valid, false, SyntheticPayload(), DateOnly.FromDateTime(DateTime.Today)));
    }
}
