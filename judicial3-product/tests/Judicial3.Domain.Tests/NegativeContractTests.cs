using Judicial3.Domain;
using Xunit;

namespace Judicial3.Domain.Tests;

/// <summary>
/// 未經人工確認的條陳不得成為正式文件（v8 §3.6 單一事實來源、R-12）。
/// </summary>
public sealed class NegativeContractTests
{
    private static Brief BriefWith(DraftState state) =>
        new(BriefId.New(), CaseId.New(), DocumentSlot.Acceptance, [new BriefSection(0, "一、受理案由", "虛構內容", [])], state, 1);

    [Theory]
    [InlineData(DraftState.Draft)]
    [InlineData(DraftState.Stale)]
    [InlineData(DraftState.Rejected)]
    public void UnconfirmedBriefCannotBecomeADocument(DraftState state) =>
        Assert.Throws<InvalidOperationException>(() => BriefWith(state).RequireConfirmed());

    [Fact]
    public void ConfirmedBriefIsExportable()
    {
        var brief = BriefWith(DraftState.Confirmed);
        Assert.Same(brief, brief.RequireConfirmed());
    }
}
