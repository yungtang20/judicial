using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Privacy.Tests;

// #16 Q1：SanitizedPayload 只能在 Privacy 專案內產出——沒有公開建構子，
// 外部組件（含 Desktop）拿到的載荷一律經 Gateway／Pseudonymizer。
// #16 Q4：MappingSha256 是 token→id 對照表的決定性雜湊（不含原文），供落地稽核。
public sealed class OutboundPayloadBoundaryTests
{
    [Fact]
    public void SanitizedPayloadHasNoPublicConstructor()
    {
        ConstructorInfo[] publicCtors = typeof(SanitizedPayload).GetConstructors(BindingFlags.Public | BindingFlags.Instance);
        Assert.Empty(publicCtors);
    }

    [Fact]
    public void MappingSha256IsDeterministicForSameMapping()
    {
        var p = new Pseudonymizer(Guid.NewGuid());
        p.Sanitize("李小明報案", [new SensitiveSpan(0, 3, "victim-0")]);
        string first = p.BuildContext().MappingSha256;
        string second = p.BuildContext().MappingSha256;
        Assert.Equal(first, second);
        Assert.Matches("^[0-9A-F]{64}$", first);
    }

    [Fact]
    public void MappingSha256DiffersWhenMappingDiffers()
    {
        var p = new Pseudonymizer(Guid.NewGuid());
        string empty = p.BuildContext().MappingSha256;

        var q = new Pseudonymizer(Guid.NewGuid());
        q.Sanitize("王大明到案", [new SensitiveSpan(0, 3, "suspect-0")]);
        string nonEmpty = q.BuildContext().MappingSha256;

        Assert.NotEqual(empty, nonEmpty);
    }

    [Fact]
    public void MappingSha256CoversTokenToEntityPairs()
    {
        var p = new Pseudonymizer(Guid.NewGuid());
        SanitizedPayload payload = p.Sanitize("李小明與王大明", [
            new SensitiveSpan(0, 3, "victim-0"),
            new SensitiveSpan(4, 3, "suspect-0")]);
        PseudonymizationContext context = p.BuildContext();

        // 獨立重算：對排序後的 (token, entityId) 對列取 SHA-256，與 context 報告值一致。
        string canonical = System.Text.Json.JsonSerializer.Serialize(
            context.Mapping
                .OrderBy(e => e.Key, StringComparer.Ordinal)
                .Select(e => new { e.Key, EntityId = e.Value.EntityId }));
        string expected = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
        Assert.Equal(expected, context.MappingSha256);
    }
}
