using System.Globalization;
using Judicial3.Application;
using Judicial3.Domain;
using Judicial3.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Judicial3.Storage.Tests;

public sealed class CoreIssuePersistenceTests : IDisposable
{
    private sealed class Factory : ICaseStoreFactory
    {
        public ICaseStore CreateNew(string path) => SourceStore.CreateNew(path);
        public ICaseStore OpenExisting(string path) => SourceStore.OpenExisting(path);
    }

    private static readonly DateTimeOffset At =
        DateTimeOffset.Parse("2026-12-03T09:00:00+08:00", CultureInfo.InvariantCulture);

    private readonly string directory = Path.Combine(
        Path.GetTempPath(), "Judicial3-CoreIssueTests-" + Guid.NewGuid().ToString("N"));

    public CoreIssuePersistenceTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, recursive: true);

    private CaseApplication Open() => CaseApplication.OpenOrCreate(new Factory(), directory);

    [Fact]
    public void IssueAndGapRoundTripPreservesRunLinksAndBasisQuotes()
    {
        CaseApplication app = Open();
        CaseSummary summary = app.CreateCase(At, "虛構爭點案");
        SourceRecord source = app.AppendSource(summary.Id, 0, "虛構：甲稱乙拿走其物品。", At);
        Participant participant = app.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);
        var research = app.RunOfflineResearch(summary.Id, source.Revision, participant.Id,
            ["THEFT"], At, factElementIds: ["THEFT_TAKING"]);
        Guid runId = research.Run.RunId;
        Guid elementId = app.ListAnalysisRuns(summary.Id).Single().Elements[0].ElementId;
        SourceReference quote = new(source.Id, source.Revision, 0, 3);

        IssueRecord issue = app.AddIssue(summary.Id, runId, IssueKind.Fact,
            "行為時物品由誰持有", At, [elementId], ["THEFT"], [quote]);
        GapRecord gap = app.AddGap(summary.Id, runId, GapCategory.ObjectiveTrace,
            "待取得監視器畫面", At, [issue.Id], [elementId]);

        CaseApplication reopened = Open();
        IssueRecord restoredIssue = Assert.Single(reopened.ListIssues(summary.Id));
        GapRecord restoredGap = Assert.Single(reopened.ListGaps(summary.Id));

        Assert.Equal(runId, restoredIssue.RunId);
        Assert.Equal(runId, restoredGap.RunId);
        Assert.Equal(["THEFT"], restoredIssue.CandidateOffenseIds);
        SourceReference restoredQuote = Assert.Single(restoredIssue.BasisQuotes);
        Assert.Equal(quote, restoredQuote);
        Assert.Equal(issue.Id, Assert.Single(restoredGap.IssueIds));
        Assert.Equal(elementId, Assert.Single(restoredGap.ElementIds));
    }

    [Fact]
    public void ConfirmIssueAppendsHistoryAndCannotBeRepeated()
    {
        CaseApplication app = Open();
        CaseSummary summary = app.CreateCase(At, "虛構爭點確認案");
        IssueRecord issue = app.AddIssue(summary.Id, null, IssueKind.Law,
            "是否適用竊盜或侵占遺失物", At, [], [], []);

        app.ConfirmIssue(summary.Id, issue.Id, "審查者", At.AddMinutes(1));

        using var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = CaseApplication.DatabasePathFor(directory),
                Pooling = false
            }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM issue_status_change WHERE issue_id = $id";
        command.Parameters.AddWithValue("$id", issue.Id.Value.ToString("D"));
        Assert.Equal(2L, command.ExecuteScalar());
        Assert.Throws<InvalidOperationException>(() =>
            app.ConfirmIssue(summary.Id, issue.Id, "審查者", At.AddMinutes(2)));
    }

    [Fact]
    public void GapCannotLinkIssueFromAnotherCase()
    {
        CaseApplication app = Open();
        CaseSummary first = app.CreateCase(At, "虛構案件一");
        CaseSummary second = app.CreateCase(At, "虛構案件二");
        IssueRecord issue = app.AddIssue(first.Id, null, IssueKind.Fact,
            "案件一的爭點", At, [], [], []);

        Assert.Throws<InvalidOperationException>(() => app.AddGap(second.Id, null,
            GapCategory.ProcedureCheck, "不得跨案件連結", At, [issue.Id], []));
        Assert.Empty(app.ListGaps(second.Id));
    }
}
