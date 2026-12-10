using Judicial3.Application;
using Judicial3.Domain;
using Judicial3.Legal.Analysis;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Judicial3.Storage.Tests;

public sealed class EvidenceEventTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-EvidenceEventTests-" + Guid.NewGuid().ToString("N"));
    private readonly Factory factory = new();
    public EvidenceEventTests() => Directory.CreateDirectory(directory);
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, recursive: true);
    }

    [Fact]
    public void WithdrawalMarksOnlyLinkedRunAndQuestionStale()
    {
        var app = CaseApplication.OpenOrCreate(factory, directory);
        var id = app.CreateCase(DateTimeOffset.UtcNow, "【虛構】證據撤回").Id;
        app.AppendSource(id, 0, "完全虛構的來源文字", DateTimeOffset.UtcNow);
        var affectedRun = AddRun(app, id, "E1", "FRAUD_DECEPTION", "FRAUD_TAKING");
        AddRun(app, id, "E2", "FRAUD_DAMAGE", "CIVIL_DELAY");
        Guid unreadableRun = app.AddAnalysisRun(id, 1, "legacy", "unknown", new string('c', 64), null, null, true,
            "not-json",
            [new AnalysisElementInput("舊分析", "舊要件", "", "", ElementStatus.Unknown, ElementInference.SourceMissing, [])],
            [], [], DateTimeOffset.UtcNow).RunId;
        var participant = app.AddParticipant(id, "虛構甲", ParticipantRole.Victim, []);
        var affected = AddConfirmedQuestion(app, id, participant.Id, "FRAUD_DECEPTION");
        var unaffected = AddConfirmedQuestion(app, id, participant.Id, "FRAUD_DAMAGE");

        EvidenceEventView view = app.RecordEvidenceEvent(id, "E1", EvidenceEventKind.Withdrawn, [], null, DateTimeOffset.UtcNow);

        Assert.Equal(affectedRun, Assert.Single(view.RunImpacts).RunId);
        Assert.Equal("FRAUD_DECEPTION", view.RunImpacts[0].ElementId);
        Assert.Equal("FRAUD_TAKING", Assert.Single(view.RunImpacts[0].CandidateIds));
        Assert.Equal(affected, Assert.Single(view.QuestionIds));
        Assert.Equal(unreadableRun, Assert.Single(view.Event.UnassessedRunIds));
        var runs = app.ListAnalysisRuns(id);
        Assert.True(runs.Single(run => run.Run.RunId == affectedRun).IsStale);
        Assert.False(runs.Single(run => run.Run.RunId != affectedRun && run.Run.RunId != unreadableRun).IsStale);
        Assert.False(runs.Single(run => run.Run.RunId == unreadableRun).IsStale);
        var questions = app.ListQuestions(id);
        Assert.Equal(DraftState.Stale, questions.Single(question => question.Id.Value == affected).Review);
        Assert.Equal(DraftState.Confirmed, questions.Single(question => question.Id.Value == unaffected).Review);
        Assert.Equal("Stale", app.ReadAllQuestionMeta(id)[affected.ToString("D")].Status);
        Assert.Single(app.ListEvidenceEvents(id));
    }

    [Fact]
    public void AddedAndModifiedEventsAffectOnlyNamedElementsAndRejectUnknownWithoutPartialWrite()
    {
        var app = CaseApplication.OpenOrCreate(factory, directory);
        var id = app.CreateCase(DateTimeOffset.UtcNow, "【虛構】證據新增").Id;
        app.AppendSource(id, 0, "完全虛構的來源文字", DateTimeOffset.UtcNow);
        Guid affectedRun = AddRun(app, id, "E2", "FRAUD_DAMAGE", "CIVIL_DELAY");
        AddRun(app, id, "E1", "FRAUD_DECEPTION", "FRAUD_TAKING");

        EvidenceEventView added = app.RecordEvidenceEvent(id, "E3", EvidenceEventKind.Added,
            ["FRAUD_DAMAGE"], "新增虛構附件", DateTimeOffset.UtcNow);
        EvidenceEventView modified = app.RecordEvidenceEvent(id, "E3", EvidenceEventKind.Modified,
            ["FRAUD_DAMAGE"], "內容矛盾", DateTimeOffset.UtcNow);

        Assert.Equal(affectedRun, Assert.Single(added.RunImpacts).RunId);
        Assert.Equal("FRAUD_DAMAGE", added.RunImpacts[0].ElementId);
        Assert.Equal("CIVIL_DELAY", Assert.Single(added.RunImpacts[0].CandidateIds));
        Assert.Equal(2, app.ListEvidenceEvents(id).Count);
        Assert.Equal("EVIDENCE_MODIFIED:E3", Assert.Single(modified.RunImpacts[0].Reasons));

        Assert.Throws<LegalAnalysisException>(() => app.RecordEvidenceEvent(id, "E4", EvidenceEventKind.Added,
            ["NOT_A_REAL_ELEMENT"], null, DateTimeOffset.UtcNow));
        Assert.Equal(2, app.ListEvidenceEvents(id).Count);
        Assert.Throws<LegalAnalysisException>(() => app.RecordEvidenceEvent(id, "E5", EvidenceEventKind.Withdrawn,
            [], null, DateTimeOffset.UtcNow));
        Assert.Equal(2, app.ListEvidenceEvents(id).Count);
    }

    [Fact]
    public void MigrationFromV19AddsEventTablesAndPreservesSources()
    {
        var app = CaseApplication.OpenOrCreate(factory, directory);
        var id = app.CreateCase(DateTimeOffset.UtcNow, "【虛構】遷移").Id;
        app.AppendSource(id, 0, "不可遺失的虛構來源", DateTimeOffset.UtcNow);
        string database = app.DatabasePath;
        using (var connection = new SqliteConnection($"Data Source={database}"))
        {
            connection.Open();
            Execute(connection, "DROP TABLE IF EXISTS evidence_question_impact; DROP TABLE IF EXISTS evidence_impact; DROP TABLE IF EXISTS evidence_event; PRAGMA user_version = 19;");
        }

        var reopened = CaseApplication.OpenOrCreate(factory, directory);
        Assert.Equal(1L, (long)reopened.ReadSources(id)[0].Revision);
        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v19-*.bak"));
        using var versionConnection = new SqliteConnection($"Data Source={database}");
        versionConnection.Open();
        using var version = versionConnection.CreateCommand();
        version.CommandText = "PRAGMA user_version";
        Assert.Equal(21L, (long)version.ExecuteScalar()!);
        reopened.RecordEvidenceEvent(id, "E1", EvidenceEventKind.Added, ["FRAUD_DAMAGE"], null, DateTimeOffset.UtcNow);
        Assert.Single(reopened.ListEvidenceEvents(id));
    }

    private static Guid AddRun(CaseApplication app, CaseId id, string evidenceId, string elementId, string candidateId)
    {
        string raw = """
            {"draft":{"caseId":"TEST","status":"RESEARCH_ONLY","legalConclusion":"WITHHELD","fieldUsePermitted":false,
            "formalApproved":false,"modelAvailable":false,"requiresHumanReview":true,"eventDateApplicability":"NOT_VERIFIED",
            "elements":[{"elementId":"{{elementId}}","name":"虛構要件","statute":"待核","sourceIds":[],"elementStatus":"NOT_DETERMINED",
            "evidenceSupportIds":[],"evidenceOpposeIds":[],"relatedFactIds":[],"requirement":"待查"}],
            "evidenceRelations":[{"evidenceId":"{{evidenceId}}","elementId":"{{elementId}}","direction":"SUPPORTED","directionStatus":"UNVERIFIED"}],
            "gaps":[],"candidateOffenses":[{"candidateId":"{{candidateId}}","offense":"虛構候選","status":"unknown",
            "elementIds":["{{elementId}}"],"sourceIds":[]}]}}
            """;
        raw = raw.Replace("{{elementId}}", elementId).Replace("{{evidenceId}}", evidenceId).Replace("{{candidateId}}", candidateId);
        return app.AddAnalysisRun(id, 1, "offline-legal-research-v1", "none-deterministic", new string('a', 64), null, null,
            true, raw,
            [new AnalysisElementInput("虛構候選", elementId, "", "", ElementStatus.Unknown, ElementInference.SourceMissing, [])],
            [], [new CandidateOffenseInput("虛構候選", "unknown", "", "", [])], DateTimeOffset.UtcNow).RunId;
    }

    private static Guid AddConfirmedQuestion(CaseApplication app, CaseId id, ParticipantId participantId, string elementId)
    {
        var question = app.AddQuestion(id, participantId, null, "虛構問句" + elementId, "虛構目的", []);
        app.ReviewQuestion(id, question.Id, true);
        app.SaveQuestionMeta(id, question.Id.Value, "Draft", 1, null, elementId, "虛構事實", null, null, null, false, DateTimeOffset.UtcNow);
        return question.Id.Value;
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private sealed class Factory : ICaseStoreFactory
    {
        public ICaseStore CreateNew(string databasePath) => SourceStore.CreateNew(databasePath);
        public ICaseStore OpenExisting(string databasePath) => SourceStore.OpenExisting(databasePath);
    }
}
