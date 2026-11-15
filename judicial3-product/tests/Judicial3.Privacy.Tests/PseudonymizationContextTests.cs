using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Privacy.Tests;

// Q9 決定的 seam：PseudonymizationContext 是本機專用的 token 對照與還原資料，
// 不得序列化進入對外請求；SanitizedPayload 是「對外可送」的載荷，不得帶個資。
public sealed class PseudonymizationContextTests
{
    private const string CaseText = "轉帳100元給李小明";

    private static (Pseudonymizer P, SanitizedPayload Payload, PseudonymizationContext Context) Fixture()
    {
        var p = new Pseudonymizer(Guid.NewGuid());
        SanitizedPayload payload = p.Sanitize(CaseText, [new SensitiveSpan(7, 3, "victim-1")]); // 李小明
        return (p, payload, p.BuildContext());
    }

    [Fact]
    public void ContextHoldsTokenMappingAndRestoresLocally()
    {
        var (p, payload, context) = Fixture();
        string restored = p.Restore(payload.Text, context);
        Assert.Contains("李小明", restored);
        Assert.Equal(CaseText, restored);
    }

    [Fact]
    public void OutboundPayloadCarriesNoOriginalsNoTokenTableNoCaseId()
    {
        var (_, payload, _) = Fixture();
        string json = System.Text.Json.JsonSerializer.Serialize(payload);
        Assert.DoesNotContain("李小明", json);
        Assert.Contains("[P-", json); // 假名記號本身可以出
        Assert.DoesNotContain("CaseId", json, System.StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Original", json, System.StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ContextRetainsOriginalMappingWhenCallerChangesSourceDictionary()
    {
        var (p, payload, original) = Fixture();
        var source = new Dictionary<string, TokenEntry>(original.Mapping);
        var context = new PseudonymizationContext(original.CaseId, source);
        var token = source.Keys.Single();
        source[token] = source[token] with { Original = "王大明" };

        Assert.Equal(CaseText, p.Restore(payload.Text, context));
    }

    [Fact]
    public void RestoreRejectsForeignCaseContext()
    {
        var p1 = new Pseudonymizer(Guid.NewGuid());
        var p2 = new Pseudonymizer(Guid.NewGuid());
        SanitizedPayload payload2 = p2.Sanitize("王小明來了", [new SensitiveSpan(0, 3, "victim-2")]);
        PseudonymizationContext context2 = p2.BuildContext();
        string foreignToken = context2.Mapping.Keys.Single();
        Assert.Throws<UnknownTokenException>(() => p1.Restore(foreignToken, context2));
    }
}
