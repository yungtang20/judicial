using Judicial3.Domain;
using Xunit;

namespace Judicial3.Domain.Tests;

public sealed class CaseRecordTests
{
    [Fact]
    public void AppendingPreservesOriginalAndStalesPreviouslyConfirmedAnalysis()
    {
        var id = CaseId.New();
        var record = new CaseRecord(id, "暫名");
        var at = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        var original = record.AppendSource("原始虛構陳述", at);
        var draft = record.AddAnalysisDraft("候選分析", original.Revision);
        record.ReviewAnalysis(draft.Id, approve: true);

        record.AppendSource("補充虛構陳述", at.AddMinutes(1));

        Assert.Equal(id, record.Id);
        Assert.Equal(new[] { "原始虛構陳述", "補充虛構陳述" }, record.Sources.Select(x => x.Text));
        Assert.Equal(DraftState.Stale, Assert.Single(record.Drafts).State);
        Assert.Throws<InvalidOperationException>(() => record.ReviewAnalysis(draft.Id, approve: true));
    }

    [Fact]
    public void AnalysisFromOldRevisionCannotBeAddedAsCurrent()
    {
        var record = new CaseRecord(CaseId.New(), "暫名");
        record.AppendSource("第一筆", DateTimeOffset.UtcNow);
        record.AppendSource("第二筆", DateTimeOffset.UtcNow);
        Assert.Throws<InvalidOperationException>(() => record.AddAnalysisDraft("舊分析", 1));
    }

    [Fact]
    public void ReviewingWhileEnumeratingDraftsDoesNotBreakTheLoop()
    {
        var record = new CaseRecord(CaseId.New(), "暫名");
        record.AppendSource("案件來源", DateTimeOffset.UtcNow);
        var first = record.AddAnalysisDraft("候選甲", record.Revision);
        var second = record.AddAnalysisDraft("候選乙", record.Revision);
        foreach (var draft in record.Drafts) record.ReviewAnalysis(draft.Id, approve: true);
        Assert.Equal(DraftState.Confirmed, record.Drafts.Single(d => d.Id == first.Id).State);
        Assert.Equal(DraftState.Confirmed, record.Drafts.Single(d => d.Id == second.Id).State);
    }

    [Fact]
    public void EmptyDraftIdIsRejectedBeforeLookup()
    {
        var record = new CaseRecord(CaseId.New(), "暫名");
        record.AppendSource("來源", DateTimeOffset.UtcNow);
        Assert.Throws<ArgumentException>(() => record.ReviewAnalysis(Guid.Empty, approve: true));
    }

    [Fact]
    public void AnotherCaseCannotReviewDraft()
    {
        var first = new CaseRecord(CaseId.New(), "第一案");
        var second = new CaseRecord(CaseId.New(), "第二案");
        first.AppendSource("來源", DateTimeOffset.UtcNow);
        var draft = first.AddAnalysisDraft("草稿", first.Revision);
        Assert.Throws<KeyNotFoundException>(() => second.ReviewAnalysis(draft.Id, approve: true));
    }

    [Fact]
    public void RejectedDraftCannotBeConfirmedLater()
    {
        var record = new CaseRecord(CaseId.New(), "暫名");
        record.AppendSource("來源", DateTimeOffset.UtcNow);
        var draft = record.AddAnalysisDraft("草稿", record.Revision);
        Assert.Equal(DraftState.Rejected, record.ReviewAnalysis(draft.Id, approve: false).State);
        Assert.Throws<InvalidOperationException>(() => record.ReviewAnalysis(draft.Id, approve: true));
    }
}
