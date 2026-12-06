using System.Globalization;
using Judicial3.Ai;
using Judicial3.Application;
using Judicial3.Application.FollowUp;
using Judicial3.Domain;
using Judicial3.Legal.Interview;
using Judicial3.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Judicial3.Storage.Tests;

/// <summary>
/// FOLLOWUP-UI-001：動態追問的落庫、還原與 append-only 約束；全部為虛構資料。
/// </summary>
public sealed class FollowUpPersistenceTests : IDisposable
{
    private sealed class Factory : ICaseStoreFactory
    {
        public ICaseStore CreateNew(string path) => SourceStore.CreateNew(path);
        public ICaseStore OpenExisting(string path) => SourceStore.OpenExisting(path);
    }

    private static readonly DateTimeOffset At =
        DateTimeOffset.Parse("2026-11-28T09:00:00+08:00", CultureInfo.InvariantCulture);
    private const string Digest = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string Text = "虛構案情：報案人稱遭詐欺取財，尚未提出匯款證明。";

    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-FollowUpTests-" + Guid.NewGuid().ToString("N"));

    public FollowUpPersistenceTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, recursive: true);

    private CaseApplication Open() => CaseApplication.OpenOrCreate(new Factory(), directory);

    private string Pathname => CaseApplication.DatabasePathFor(directory);

    private (CaseApplication App, CaseId Case, ParticipantId Target, Guid RunId) Seeded(string name = "虛構追問案")
    {
        var app = Open();
        var summary = app.CreateCase(At, name);
        var source = app.AppendSource(summary.Id, 0, Text, At);
        var target = app.AddParticipant(summary.Id, "詢問對象", ParticipantRole.Victim, []).Id;
        var run = app.AddAnalysisRun(
            summary.Id, source.Revision, "rules-v1", "fake-model", Digest, legalSourceDigest: null,
            operationId: null, requiresHumanReview: true, rawJson: "{}",
            [
                new AnalysisElementInput("詐欺取財", "施用詐術", "報案人稱遭詐欺", "", ElementStatus.Unknown,
                    ElementInference.AiInference, []),
                new AnalysisElementInput("詐欺取財", "取得財物", "尚未提出匯款證明", "", ElementStatus.Disputed,
                    ElementInference.AiInference, []),
            ], [], At);
        return (app, summary.Id, target, run.RunId);
    }

    private static string ManifestPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        for (int depth = 0; depth < 8 && directory is not null; depth++, directory = directory.Parent)
        {
            string candidate = Path.Combine(directory.FullName, "evaluation", "legal-sources", "manifest.json");
            if (File.Exists(candidate)) return candidate;
        }
        throw new InvalidOperationException("找不到法源 manifest");
    }

    private SqliteConnection OpenRaw()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Pathname, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static long Scalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (long)command.ExecuteScalar()!;
    }

    [Fact]
    public void StartPersistsFirstRoundPendingDraftsAndSurvivesReopen()
    {
        var (app, caseId, target, runId) = Seeded();

        Assert.Null(app.ReadFollowUp(caseId));
        FollowUpSessionView session = app.StartFollowUp(caseId, target.Value, runId, null, null, At);

        Assert.Equal(1, session.FollowUpRound);
        Assert.False(session.RightsExercised);
        Assert.False(session.HumanEnded);
        Assert.Equal(2, session.Elements.Count);
        Assert.Equal(2, session.Drafts.Count);
        Assert.All(session.Drafts, draft =>
        {
            Assert.Equal(FollowUpDisposition.PendingReview.ToString(), draft.Disposition);
            Assert.Equal(FollowUpAnswerClass.None.ToString(), draft.TriggerAnswerClass);
            Assert.Equal(Guid.Empty, draft.SourceQuestionId);
            Assert.True(draft.RequiresHumanReview);
            Assert.False(draft.FieldUsePermitted);
            Assert.Equal(FollowUpContract.LegalConclusionWithheld, draft.LegalConclusion);
            Assert.Equal(FollowUpContract.ResearchDraftStatus, draft.Status);
        });
        Assert.Contains(session.Events, e => e.Kind == FollowUpEventKind.QuestionsProposed.ToString());
        Assert.Empty(session.Answers);

        FollowUpSessionView reopened = Assert.IsType<FollowUpSessionView>(Open().ReadFollowUp(caseId));
        Assert.Equal(session.Drafts.Select(d => d.QuestionId), reopened.Drafts.Select(d => d.QuestionId));
        Assert.Equal(1, reopened.FollowUpRound);
    }

    [Fact]
    public void ReviewAndAnswerPersistAndTablesAreAppendOnly()
    {
        var (app, caseId, target, runId) = Seeded();
        FollowUpSessionView session = app.StartFollowUp(caseId, target.Value, runId, 3, 2, At);
        Guid accepted = session.Drafts[0].QuestionId;
        Guid rejected = session.Drafts[1].QuestionId;

        FollowUpSessionView reviewed = app.ReviewFollowUp(caseId, accepted, "accept", null, "審查者", At);
        Assert.Equal(FollowUpDisposition.Accepted.ToString(), reviewed.Drafts.Single(d => d.QuestionId == accepted).Disposition);
        reviewed = app.ReviewFollowUp(caseId, rejected, "reject", null, "審查者", At);
        Assert.Equal(FollowUpDisposition.Rejected.ToString(), reviewed.Drafts.Single(d => d.QuestionId == rejected).Disposition);

        FollowUpException notAccepted = Assert.Throws<FollowUpException>(() =>
            app.AnswerFollowUp(caseId, rejected, "我於十一月一日交付現金。", At));
        Assert.Equal("QUESTION_NOT_ACCEPTED", notAccepted.Code);

        FollowUpDecisionView decision = app.AnswerFollowUp(caseId, accepted, "我於十一月一日在便利商店交付現金。", At);
        Assert.Equal("ClearStatement", decision.AnswerClass);
        Assert.Equal("UNVERIFIED_STATEMENT", decision.AnswerStatus);
        // 第 1 輪草稿已涵蓋另一個待查要件；重複的缺口與意圖不再重提。
        Assert.Equal("Stop", decision.Action);
        Assert.Equal("DuplicateQuestion", decision.StopReason);
        Assert.Empty(decision.Drafts);

        FollowUpSessionView afterAnswer = app.ReadFollowUp(caseId)!;
        Assert.Equal(1, afterAnswer.FollowUpRound);
        Assert.Equal(2, afterAnswer.Drafts.Count);
        FollowUpAnswerView answer = Assert.Single(afterAnswer.Answers);
        Assert.Equal(accepted, answer.QuestionId);
        Assert.Equal("ClearStatement", answer.AnswerClass);

        using var connection = OpenRaw();
        Assert.Throws<SqliteException>(() => Execute(connection, "UPDATE follow_up_answer SET content = content"));
        Assert.Throws<SqliteException>(() => Execute(connection, "DELETE FROM follow_up_answer"));
        Assert.Throws<SqliteException>(() => Execute(connection, "DELETE FROM follow_up_draft"));
        Assert.Throws<SqliteException>(() => Execute(connection, "UPDATE follow_up_draft SET element_name = element_name"));
        Assert.Throws<SqliteException>(() => Execute(connection, "DELETE FROM follow_up_event"));

        FollowUpSessionView ended = app.EndFollowUp(caseId, "審查者", At);
        Assert.True(ended.HumanEnded);
        FollowUpException endedAgain = Assert.Throws<FollowUpException>(() =>
            app.StartFollowUp(caseId, target.Value, runId, null, null, At));
        Assert.Equal("SESSION_ENDED", endedAgain.Code);
    }

    [Fact]
    public void AnswerWithRemainingOpenElementGeneratesNextRoundDraft()
    {
        var (app, caseId, target, runId) = Seeded();
        FollowUpSessionView session = app.StartFollowUp(caseId, target.Value, runId, 3, 1, At);
        Guid question = Assert.Single(session.Drafts).QuestionId;
        app.ReviewFollowUp(caseId, question, "accept", null, "審查者", At);

        FollowUpDecisionView decision = app.AnswerFollowUp(caseId, question, "我於十一月一日在便利商店交付現金。", At);

        Assert.Equal("AskFollowUp", decision.Action);
        Assert.Equal(2, decision.NextFollowUpRound);
        FollowUpDraftView next = Assert.Single(decision.Drafts);
        Assert.Equal(2, next.FollowUpRound);
        Assert.Equal(question, next.SourceQuestionId);
        Assert.Equal("ClearStatement", next.TriggerAnswerClass);
        Assert.Equal("PendingReview", next.Disposition);
        Assert.Equal(2, app.ReadFollowUp(caseId)!.FollowUpRound);
    }

    [Fact]
    public void RightsExerciseEndsTheSessionAndBlocksFurtherAnswers()
    {
        var (app, caseId, target, runId) = Seeded();
        FollowUpSessionView session = app.StartFollowUp(caseId, target.Value, runId, null, null, At);
        Guid question = session.Drafts[0].QuestionId;
        app.ReviewFollowUp(caseId, question, "accept", null, "審查者", At);

        FollowUpDecisionView decision = app.AnswerFollowUp(caseId, question, "我要保持緘默，請律師到場。", At);
        Assert.Equal("Stop", decision.Action);
        Assert.Equal("RightsExercised", decision.StopReason);
        Assert.True(app.ReadFollowUp(caseId)!.RightsExercised);

        FollowUpException blocked = Assert.Throws<FollowUpException>(() =>
            app.AnswerFollowUp(caseId, question, "補充說明。", At));
        Assert.Equal("SESSION_ENDED", blocked.Code);
    }

    [Fact]
    public void StaleRunMissingRunAndUnknownTargetAreRejected()
    {
        var (app, caseId, target, runId) = Seeded();
        app.AppendSource(caseId, 1, "報案人補充：已提出匯款單據。", At.AddHours(1));

        FollowUpException stale = Assert.Throws<FollowUpException>(() =>
            app.StartFollowUp(caseId, target.Value, runId, null, null, At));
        Assert.Equal("RUN_STALE", stale.Code);

        var fresh = Seeded("虛構追問案二");
        FollowUpException noRun = Assert.Throws<FollowUpException>(() =>
            fresh.App.StartFollowUp(fresh.Case, fresh.Target.Value, Guid.NewGuid(), null, null, At));
        Assert.Equal("RUN_NOT_FOUND", noRun.Code);

        FollowUpException noTarget = Assert.Throws<FollowUpException>(() =>
            fresh.App.StartFollowUp(fresh.Case, Guid.NewGuid(), fresh.RunId, null, null, At));
        Assert.Equal("TARGET_NOT_FOUND", noTarget.Code);
    }

    [Fact]
    public void UnspecifiedSnapshotParagraphStaysUnverifiedThroughRunAndFollowUp()
    {
        var catalog = LegalSourceCatalog.LoadFromFile(ManifestPath());
        LegalCitation citation = catalog.Resolve("洗錢防制法#19#99");
        Assert.False(citation.IsVerified);
        var app = Open();
        var summary = app.CreateCase(At, "虛構未核對項次案");
        var source = app.AppendSource(summary.Id, 0, Text, At);
        var target = app.AddParticipant(summary.Id, "虛構被害人", ParticipantRole.Victim, []).Id;
        var run = app.AddAnalysisRun(
            summary.Id, source.Revision, "rules-v1", "fake-model", Digest, legalSourceDigest: null,
            operationId: null, requiresHumanReview: true, rawJson: "{}",
            [
                new AnalysisElementInput("洗錢", "主觀意圖", "項次未核對", "", ElementStatus.Unknown,
                    ElementInference.SourceMissing, [], ArticleKey: citation.ArticleKey ?? AnalysisElementInput.UnspecifiedArticleKey,
                    LawVersionId: citation.LawVersionId ?? AnalysisElementInput.UnresolvedLawVersionId,
                    VerificationStatus: citation.IsVerified ? LegalVerificationStatus.Verified : LegalVerificationStatus.LegalSourceUnverified)
            ], [], At);

        FollowUpSessionView session = app.StartFollowUp(summary.Id, target.Value, run.RunId, null, null, At);

        Assert.NotEmpty(session.Drafts);
        Assert.All(session.Drafts, draft =>
        {
            Assert.Null(draft.LegalBasis);
            Assert.Equal("NOT_PROVIDED", draft.BasisStatus);
            Assert.Equal("WITHHELD", draft.LegalConclusion);
            Assert.False(draft.FieldUsePermitted);
        });
        Assert.All(app.ListAnalysisRuns(summary.Id).Single().Elements,
            element => Assert.Equal(LegalVerificationStatus.LegalSourceUnverified, element.VerificationStatus));
    }

    [Fact]
    public void VersionSeventeenDatabaseMigratesToEighteenWithBackup()
    {
        var (app, caseId, target, runId) = Seeded();
        app.StartFollowUp(caseId, target.Value, runId, null, null, At);

        using (var connection = OpenRaw())
        {
            Execute(connection, "DROP TABLE follow_up_session");
            Execute(connection, "DROP TABLE follow_up_element");
            Execute(connection, "DROP TABLE follow_up_draft");
            Execute(connection, "DROP TABLE follow_up_answer");
            Execute(connection, "DROP TABLE follow_up_event");
            Execute(connection, "PRAGMA user_version = 17");
            Assert.Equal(17L, Scalar(connection, "PRAGMA user_version"));
        }

        var migrated = Open();

        Assert.Equal(runId, Assert.Single(migrated.ListAnalysisRuns(caseId)).Run.RunId);
        Assert.Null(migrated.ReadFollowUp(caseId));
        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v17-*.bak"));

        using var reopened = OpenRaw();
        Assert.Equal(21L, Scalar(reopened, "PRAGMA user_version"));
        Assert.Equal(5L, Scalar(reopened,
            "SELECT COUNT(1) FROM sqlite_master WHERE type = 'table' AND name LIKE 'follow_up_%'"));
        Assert.True(Scalar(reopened,
            "SELECT COUNT(1) FROM sqlite_master WHERE type = 'trigger' AND name LIKE 'follow_up_%'") >= 9);
    }
}