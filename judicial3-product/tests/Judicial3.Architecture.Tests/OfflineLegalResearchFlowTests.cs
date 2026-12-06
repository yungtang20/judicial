using System.Text.Json;
using Judicial3.Application;
using Judicial3.Application.LegalResearch;
using Judicial3.Application.FollowUp;
using Judicial3.Composition;
using Judicial3.Domain;
using Judicial3.Legal.Analysis;
using Judicial3.Legal.Catalog;
using Judicial3.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Judicial3.Architecture.Tests;

public sealed class OfflineLegalResearchFlowTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 4, 9, 0, 0, TimeSpan.FromHours(8));

    [Fact]
    public void ProductEntryPersistsOfflineAnalysisQuestionsAndMarksThemStale()
    {
        string directory = NewDirectory("normal");
        var application = CaseHost.OpenOrCreate(directory);
        CaseSummary summary = application.CreateCase(At, "虛構詐欺債務離線研究");
        SourceRecord source = application.AppendSource(summary.Id, 0,
            "虛構：甲向乙借款並約定還款；乙主張甲自始詐欺，雙方對借款當時意圖有爭議。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構乙", ParticipantRole.Victim, []);

        OfflineLegalResearchResult result = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, ["FRAUD_TAKING"], At,
            factElementIds: ["FRAUD_DECEPTION"], evidenceElementIds: ["FRAUD_DECEPTION"]);

        Assert.Equal("WITHHELD", ReadLegalConclusion(result.Run.RawJson));
        Assert.InRange(result.Questions.Count, 1, 12);
        Assert.Contains(result.Sources, source => source.Found);
        Assert.All(result.Sources, source => Assert.False(source.IsVerified));
        Assert.NotEmpty(result.LegalSourceDigest);

        AnalysisRunView storedRun = Assert.Single(application.ListAnalysisRuns(summary.Id));
        Assert.Equal(result.Run.RunId, storedRun.Run.RunId);
        Assert.False(storedRun.IsStale);
        Assert.All(storedRun.Elements, element =>
        {
            Assert.Equal(ElementStatus.Unknown, element.Status);
            Assert.NotEqual(LegalVerificationStatus.Verified, element.VerificationStatus);
            Assert.Equal(AnalysisElementInput.UnresolvedLawVersionId, element.LawVersionId);
        });
        Assert.Contains(storedRun.Elements, element => element.Support.Contains("未驗證", StringComparison.Ordinal));
        Assert.NotEmpty(storedRun.Gaps);

        QuestionTraceRecord[] questions = application.ListQuestionTraces(summary.Id).ToArray();
        Assert.Equal(result.Questions.Select(q => q.Id.Value).OrderBy(id => id), questions.Select(q => q.Id.Value).OrderBy(id => id));
        Assert.All(questions, question => Assert.Equal(DraftState.Draft, question.Review));
        Assert.All(questions, question => Assert.Equal(QuestionOrigin.OfflineResearch, question.Origin));
        Assert.All(application.ListCandidateOffenses(summary.Id), candidate => Assert.Equal("OfflineResearch", candidate.Origin));
        var metadata = application.ReadAllQuestionMeta(summary.Id);
        Assert.Equal(questions.Length, metadata.Count);
        Assert.All(metadata.Values, meta => Assert.False(meta.ElementVerified));

        var reopened = CaseHost.OpenOrCreate(directory);
        Assert.Equal(result.Run.RawJson, Assert.Single(reopened.ListAnalysisRuns(summary.Id)).Run.RawJson);
        Assert.Equal(questions.Select(q => q.Id), reopened.ListQuestionTraces(summary.Id).Select(q => q.Id));

        reopened.AppendSource(summary.Id, source.Revision, "虛構補充：另提出借據與催款紀錄。", At.AddMinutes(1));
        Assert.True(Assert.Single(reopened.ListAnalysisRuns(summary.Id)).IsStale);
        Assert.All(reopened.ListQuestionTraces(summary.Id), question => Assert.Equal(DraftState.Stale, question.Review));
    }

    [Fact]
    public void ExplicitCandidatePersistsTheSameSelectionAndQuestionScope()
    {
        string directory = NewDirectory("candidate-selection");
        var application = CaseHost.OpenOrCreate(directory);
        CaseSummary summary = application.CreateCase(At, "虛構竊盜離線研究");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構：有人移動他人物品，意圖待查。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);

        OfflineLegalResearchResult result = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, recordedAt: At, candidateIds: ["THEFT"], factElementIds: ["THEFT_TAKING"]);

        Assert.Equal(["THEFT"], ReadCandidateIds(result.Run.RawJson));
        using (var document = JsonDocument.Parse(result.Run.RawJson))
        {
            JsonElement selection = document.RootElement.GetProperty("selection");
            Assert.Equal(CandidateSelection.Matched, selection.GetProperty("selectionStatus").GetString());
            Assert.Equal(1, selection.GetProperty("candidates")[0].GetProperty("matchedElementIds").GetArrayLength());
        }
        Assert.Equal(103, application.ListResearchCandidates().Count);
        Assert.Contains(application.ListResearchCandidates(), candidate => candidate.CandidateId == "HOMICIDE");
        Assert.All(application.ReadAllQuestionMeta(summary.Id).Values,
            meta => Assert.StartsWith("THEFT_", meta.Element, StringComparison.Ordinal));
        Assert.DoesNotContain(application.ReadAllQuestionMeta(summary.Id).Values,
            meta => meta.Element == "FRAUD_DECEPTION");
        Assert.Equal("WITHHELD", ReadLegalConclusion(result.Run.RawJson));
        Assert.Equal("offline-candidate-research-v3", result.Run.RuleVersion);
    }

    [Fact]
    public void OfflineResearchPersistsEvidenceDirectionAdmissibilityAndWeightSeparately()
    {
        string directory = NewDirectory("evidence-state-propagation");
        var application = CaseHost.OpenOrCreate(directory);
        CaseSummary summary = application.CreateCase(At, "虛構證據狀態分離研究");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構：物品被移動，證據能力與證明力均待查。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);

        OfflineLegalResearchResult result = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, ["THEFT"], At,
            factElementIds: ["THEFT_TAKING"], evidenceElementIds: ["THEFT_TAKING"]);

        using var document = JsonDocument.Parse(result.Run.RawJson);
        JsonElement relation = document.RootElement.GetProperty("draft").GetProperty("evidenceRelations")[0];
        Assert.Equal("INSUFFICIENT", relation.GetProperty("direction").GetString());
        Assert.Equal("CALLER_ASSERTED_UNVERIFIED", relation.GetProperty("directionStatus").GetString());
        Assert.Equal("ADMISSIBILITY_UNKNOWN", relation.GetProperty("admissibilityStatus").GetString());
        Assert.Equal("PROBATIVE_VALUE_UNDETERMINED", relation.GetProperty("probativeValueStatus").GetString());

        AnalysisElementRecord element = Assert.Single(application.ListAnalysisRuns(summary.Id).Single().Elements,
            item => item.Support.Contains("E1", StringComparison.Ordinal));
        Assert.Contains("INSUFFICIENT", element.Support, StringComparison.Ordinal);
        Assert.Contains("ADMISSIBILITY_UNKNOWN", element.Support, StringComparison.Ordinal);
        Assert.Contains("PROBATIVE_VALUE_UNDETERMINED", element.Support, StringComparison.Ordinal);
        Assert.Equal(ElementStatus.Unknown, element.Status);
        Assert.Equal("WITHHELD", ReadLegalConclusion(result.Run.RawJson));
    }

    [Fact]
    public void EmptyCandidateSelectionFailsBeforeWritingAnalysis()
    {
        string directory = NewDirectory("candidate-required");
        var application = CaseHost.OpenOrCreate(directory);
        CaseSummary summary = application.CreateCase(At, "虛構未選候選研究");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構：未指定研究候選。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, recordedAt: At, candidateIds: []));

        Assert.Equal("RESEARCH_CANDIDATE_REQUIRED", error.Message);
        Assert.Empty(application.ListAnalysisRuns(summary.Id));
    }

    [Fact]
    public void CandidateWithoutAnyAssertedElementsFailsBeforeWritingAnalysis()
    {
        string directory = NewDirectory("facts-required");
        var application = CaseHost.OpenOrCreate(directory);
        CaseSummary summary = application.CreateCase(At, "虛構未勾選事實研究");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構：只有候選，沒有事實或證據要件。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, ["THEFT"], At));

        Assert.Equal("RESEARCH_FACT_ELEMENTS_REQUIRED", error.Message);
        Assert.Empty(application.ListAnalysisRuns(summary.Id));
    }

    [Fact]
    public void TemporalInputsPersistSeparatelyAndAffectResearchDigest()
    {
        string directory = NewDirectory("temporal-research");
        var application = CaseHost.OpenOrCreate(directory);
        CaseSummary summary = application.CreateCase(At, "虛構時間分離研究");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構：有人移動他人物品。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);
        DateTimeOffset eventAt = At.AddYears(-1);

        OfflineLegalResearchResult first = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, recordedAt: At, candidateIds: ["THEFT"], factElementIds: ["THEFT_TAKING"], eventAt: eventAt, procedureAt: At);
        OfflineLegalResearchResult second = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, recordedAt: At.AddMinutes(1), candidateIds: ["THEFT"],
            factElementIds: ["THEFT_TAKING"], eventAt: eventAt.AddDays(1), procedureAt: At);

        using var document = JsonDocument.Parse(first.Run.RawJson);
        JsonElement temporal = document.RootElement.GetProperty("draft").GetProperty("temporal");
        Assert.Equal(eventAt, DateTimeOffset.Parse(temporal.GetProperty("eventAt").GetString()!));
        Assert.Equal(At, DateTimeOffset.Parse(temporal.GetProperty("procedureAt").GetString()!));
        Assert.Equal("NOT_VERIFIED", temporal.GetProperty("temporalRuleStatus").GetString());
        Assert.NotEqual(first.LegalSourceDigest, second.LegalSourceDigest);
    }

    [Fact]
    public void InputDigestCoversCandidateAndFactSelections()
    {
        string directory = NewDirectory("input-digest");
        var application = CaseHost.OpenOrCreate(directory);
        CaseSummary summary = application.CreateCase(At, "虛構輸入摘要研究");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構：相同來源選擇不同候選。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);

        OfflineLegalResearchResult theft = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, ["THEFT"], At, factElementIds: ["THEFT_TAKING"]);
        OfflineLegalResearchResult fraud = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, ["FRAUD_TAKING"], At.AddMinutes(1), factElementIds: ["FRAUD_DECEPTION"]);

        Assert.NotEqual(theft.Run.InputDigest, fraud.Run.InputDigest);
        Assert.Equal(AnalysisCompletionStatus.Complete, theft.Run.CompletionStatus);
        Assert.Equal(AnalysisCompletionStatus.Complete, fraud.Run.CompletionStatus);
    }

    [Fact]
    public void EvidenceChangeAssessmentFindsStoredRunQuestionsAndCandidates()
    {
        string directory = NewDirectory("evidence-invalidation");
        var application = CaseHost.OpenOrCreate(directory);
        CaseSummary summary = application.CreateCase(At, "虛構證據失效研究");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構：有人移動他人物品。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);
        OfflineLegalResearchResult research = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, recordedAt: At, candidateIds: ["THEFT"],
            factElementIds: ["THEFT_TAKING"], evidenceElementIds: ["THEFT_TAKING"]);

        using var roundtripDocument = JsonDocument.Parse(research.Run.RawJson);
        var roundtrip = roundtripDocument.RootElement.GetProperty("draft").Deserialize<FraudDebtDraft>(
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        Assert.NotNull(roundtrip.EvidenceRelations);
        EvidenceAssessmentResult assessment = application.AssessEvidenceChange(
            summary.Id, research.Run.RunId, "E1", EvidenceChangeKind.Modified, []);

        Assert.True(assessment.RequiresRecompute);
        Assert.Equal(["THEFT"], assessment.AffectedCandidateIds);
        Assert.Contains("THEFT_TAKING", assessment.AffectedElementIds);
        Assert.Equal(application.ReadAllQuestionMeta(summary.Id).Values
            .Count(meta => assessment.AffectedElementIds.Contains(meta.Element)), assessment.AffectedQuestionIds.Count);
        Assert.Equal("EVIDENCE_MODIFIED:E1", Assert.Single(assessment.Reasons));
        Assert.NotEqual(Guid.Empty, assessment.EventId);
        var reopenedStore = SourceStore.OpenExisting(Path.Combine(directory, "development.sqlite3"));
        var stored = Assert.Single(reopenedStore.ListEvidenceEvents(summary.Id));
        Assert.Equal(assessment.EventId, stored.EventId);
        Assert.Equal(research.Run.RunId.ToString("D"), stored.RunId);
    }

    [Fact]
    public void EvidenceAssessmentOnlyReturnsQuestionsLinkedToSelectedRun()
    {
        string directory = NewDirectory("run-question-scope");
        var application = CaseHost.OpenOrCreate(directory);
        CaseSummary summary = application.CreateCase(At, "虛構多次研究證據評估");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構：同一來源產生兩次研究。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);
        OfflineLegalResearchResult first = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, recordedAt: At, candidateIds: ["THEFT"],
            factElementIds: ["THEFT_TAKING"], evidenceElementIds: ["THEFT_TAKING"]);
        OfflineLegalResearchResult second = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, recordedAt: At.AddMinutes(1), candidateIds: ["THEFT"],
            factElementIds: ["THEFT_TAKING"], evidenceElementIds: ["THEFT_TAKING"]);

        EvidenceAssessmentResult assessment = application.AssessEvidenceChange(
            summary.Id, first.Run.RunId, "E1", EvidenceChangeKind.Modified, []);

        var metadata = application.ReadAllQuestionMeta(summary.Id);
        string[] expected = first.Questions
            .Where(question => assessment.AffectedElementIds.Contains(metadata[question.Id.Value.ToString("D")].Element))
            .Select(question => question.Id.Value.ToString("D")).ToArray();
        Assert.Equal(expected.Order(), assessment.AffectedQuestionIds.Order());
        Assert.Empty(assessment.AffectedQuestionIds.Intersect(
            second.Questions.Select(question => question.Id.Value.ToString("D")), StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void UnknownWithdrawnEvidenceFailsClosed()
    {
        string directory = NewDirectory("evidence-missing");
        var application = CaseHost.OpenOrCreate(directory);
        CaseSummary summary = application.CreateCase(At, "虛構不存在證據研究");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構：有人移動他人物品。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);
        OfflineLegalResearchResult research = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, recordedAt: At, candidateIds: ["THEFT"], factElementIds: ["THEFT_TAKING"]);

        foreach (string[] elementIds in new[] { Array.Empty<string>(), new[] { "THEFT_TAKING" } })
        {
            LegalAnalysisException error = Assert.Throws<LegalAnalysisException>(() => application.AssessEvidenceChange(
                summary.Id, research.Run.RunId, "UNKNOWN", EvidenceChangeKind.Withdrawn, elementIds));
            Assert.Equal("EVIDENCE_NOT_FOUND", error.Message);
        }
    }

    [Fact]
    public void CandidateWithoutRoleQuestionsFailsBeforeWritingAnalysis()
    {
        string directory = NewDirectory("role-without-questions");
        var application = CaseHost.OpenOrCreate(directory);
        CaseSummary summary = application.CreateCase(At, "虛構候選角色不相容研究");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構：候選與問句對象角色無對應要件。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構乙", ParticipantRole.Victim, []);
        Assert.DoesNotContain("Victim", application.ListResearchCandidates()
            .Single(candidate => candidate.CandidateId == "HOMICIDE").QuestionRoles);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, recordedAt: At, candidateIds: ["HOMICIDE"],
            factElementIds: ["HOMICIDE_ACT"]));

        Assert.Equal("RESEARCH_QUESTIONS_EMPTY_FOR_ROLE", error.Message);
        Assert.Empty(application.ListAnalysisRuns(summary.Id));
        Assert.Empty(application.ListQuestionTraces(summary.Id));
    }

    [Fact]
    public void AiShapedRunCannotBeAssessedAsOfflineResearch()
    {
        string directory = NewDirectory("ai-shaped-run");
        var application = CaseHost.OpenOrCreate(directory);
        CaseSummary summary = application.CreateCase(At, "虛構 AI 分析封套");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構：先建立研究 run 再替換為 AI 封套形狀。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);
        OfflineLegalResearchResult research = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, recordedAt: At, candidateIds: ["THEFT"], factElementIds: ["THEFT_TAKING"]);
        string database = Path.Combine(directory, "development.sqlite3");
        using (var connection = new SqliteConnection($"Data Source={database}"))
        {
            connection.Open();
            using var update = connection.CreateCommand();
            update.CommandText = "UPDATE analysis_run SET raw_json = '{\"candidates\":[]}' WHERE run_id = $runId";
            update.Parameters.AddWithValue("$runId", research.Run.RunId.ToString());
            Assert.Equal(1, update.ExecuteNonQuery());
        }

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => application.AssessEvidenceChange(
            summary.Id, research.Run.RunId, "E1", EvidenceChangeKind.Modified, []));
        Assert.Equal("RESEARCH_DRAFT_INVALID", error.Message);
    }

    [Fact]
    public void MissingPublicSourceAndVersionNeverBecomeVerified()
    {
        string directory = NewDirectory("missing-source");
        string skillRoot = NewDirectory("skill-root");
        string publicDirectory = Path.Combine(skillRoot, "knowledge", "public");
        Directory.CreateDirectory(publicDirectory);
        const string text = "行為人對於構成犯罪之事實，明知並有意使其發生者，為故意。";
        File.WriteAllText(Path.Combine(publicDirectory, "minimal_public_sources.json"), $$"""
            {"schema":"lst-public-research-sources/v1","scope":"RESEARCH_ONLY_NOT_LEGAL_REVIEWED",
            "observed_at_local_date":"2026-12-04","catalog_updated_on":"2026-12-04",
            "history_and_effective_dates":"NOT_VERIFIED","sources":[{
              "id":"C0000001:13","kind":"STATUTE","name":"中華民國刑法第13條",
              "url":"https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0000001&flno=13",
              "text":"{{text}}","provenance":"SYNTHETIC_TEST",
              "text_sha256":"{{PublicSourceCatalog.ComputeTextSha256(text)}}",
              "event_date_applicability":"NOT_VERIFIED"
            }]}
            """);

        var application = CaseHost.OpenOrCreate(directory);
        CaseSummary summary = application.CreateCase(At, "虛構缺法源研究");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構：主張詐欺但法源快照不完整。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);

        OfflineLegalResearchResult result = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, ["FRAUD_TAKING"], At, skillRoot, factElementIds: ["FRAUD_DECEPTION"]);

        Assert.Contains(result.Sources, source => !source.Found);
        Assert.All(result.Sources, source => Assert.False(source.IsVerified));
        Assert.All(application.ListAnalysisRuns(summary.Id).Single().Elements, element =>
        {
            Assert.NotEqual(LegalVerificationStatus.Verified, element.VerificationStatus);
            Assert.Equal(AnalysisElementInput.UnresolvedLawVersionId, element.LawVersionId);
        });
        Assert.All(application.ReadAllQuestionMeta(summary.Id).Values,
            meta => Assert.Equal(AnalysisElementInput.UnresolvedLawVersionId, meta.LawVersionId));
        Assert.Equal("WITHHELD", ReadLegalConclusion(result.Run.RawJson));
    }

    [Fact]
    public void MetadataFailureLeavesIncompleteRunAndBlocksQuestionOperations()
    {
        string directory = NewDirectory("metadata-failure");
        var application = CaseHost.OpenOrCreate(directory);
        CaseSummary summary = application.CreateCase(At, "虛構 metadata 失敗研究");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構：用於注入 metadata 失敗。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);
        string database = Path.Combine(directory, "development.sqlite3");
        using (var connection = new SqliteConnection($"Data Source={database}"))
        {
            connection.Open();
            using var trigger = connection.CreateCommand();
            trigger.CommandText = "CREATE TRIGGER fail_offline_question_meta BEFORE INSERT ON question_meta BEGIN SELECT RAISE(ABORT, 'injected metadata failure'); END;";
            trigger.ExecuteNonQuery();
        }

        Assert.Throws<SqliteException>(() => application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, ["FRAUD_TAKING"], At, factElementIds: ["FRAUD_DECEPTION"]));

        Assert.Equal(AnalysisCompletionStatus.Incomplete,
            application.ListAnalysisRuns(summary.Id).Single().Run.CompletionStatus);
        QuestionTraceRecord question = application.ListQuestionTraces(summary.Id).First();
        foreach (Action operation in new Action[]
        {
            () => application.ReviewQuestion(summary.Id, question.Id, true),
            () => application.MarkQuestionAsked(summary.Id, question.Id, At),
            () => application.RecordAnswer(summary.Id, question.Id, "虛構回答", At)
        })
        {
            InvalidOperationException error = Assert.Throws<InvalidOperationException>(operation);
            Assert.Equal("RESEARCH_RUN_INCOMPLETE", error.Message);
        }
    }

    [Fact]
    public void VersionNineteenMigrationVerifiesLegacyOfflineQuestionLinks()
    {
        string directory = NewDirectory("v19-offline-completeness");
        var application = CaseHost.OpenOrCreate(directory);
        CaseSummary summary = application.CreateCase(At, "虛構舊版離線完整性遷移");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構：用於驗證舊 run 的問句關聯。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);
        OfflineLegalResearchResult complete = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, ["THEFT"], At, factElementIds: ["THEFT_TAKING"]);
        OfflineLegalResearchResult broken = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, ["THEFT"], At.AddMinutes(1), factElementIds: ["THEFT_TAKING"]);
        string database = Path.Combine(directory, "development.sqlite3");
        using (var connection = new SqliteConnection($"Data Source={database}"))
        {
            connection.Open();
            using var update = connection.CreateCommand();
            update.CommandText = """
                UPDATE analysis_run SET raw_json = '{"questionIds":["00000000-0000-0000-0000-000000000000"]}'
                WHERE run_id = $run;
                PRAGMA user_version = 19;
                """;
            update.Parameters.AddWithValue("$run", broken.Run.RunId.ToString("D"));
            update.ExecuteNonQuery();
            using var verifyFixture = connection.CreateCommand();
            verifyFixture.CommandText = "SELECT raw_json FROM analysis_run WHERE run_id = $run AND json_valid(raw_json) = 1";
            verifyFixture.Parameters.AddWithValue("$run", broken.Run.RunId.ToString("D"));
            Assert.Contains("00000000-0000-0000-0000-000000000000", (string)verifyFixture.ExecuteScalar()!);
        }

        var migrated = CaseHost.OpenOrCreate(directory);
        var runs = migrated.ListAnalysisRuns(summary.Id).ToDictionary(view => view.Run.RunId);

        Assert.Equal(AnalysisCompletionStatus.Complete, runs[complete.Run.RunId].Run.CompletionStatus);
        Assert.Equal(AnalysisCompletionStatus.Incomplete, runs[broken.Run.RunId].Run.CompletionStatus);
        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v19-*.bak"));
    }

    [Fact]
    public void QuestionBatchFailureLeavesIncompleteRunWithoutAiOperation()
    {
        string directory = NewDirectory("question-failure");
        var application = CaseHost.OpenOrCreate(directory);
        CaseSummary summary = application.CreateCase(At, "虛構問句失敗研究");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構：用於注入問句批次失敗。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);
        string database = Path.Combine(directory, "development.sqlite3");
        using (var connection = new SqliteConnection($"Data Source={database}"))
        {
            connection.Open();
            using var trigger = connection.CreateCommand();
            trigger.CommandText = "CREATE TRIGGER fail_offline_question BEFORE INSERT ON question BEGIN SELECT RAISE(ABORT, 'injected offline question failure'); END;";
            trigger.ExecuteNonQuery();
        }

        Assert.Throws<SqliteException>(() => application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, ["FRAUD_TAKING"], At, factElementIds: ["FRAUD_DECEPTION"]));

        using var verify = new SqliteConnection($"Data Source={database};Mode=ReadOnly;Pooling=False");
        verify.Open();
        using var operation = verify.CreateCommand();
        operation.CommandText = "SELECT COUNT(*) FROM ai_operation";
        Assert.Equal(0L, operation.ExecuteScalar());
        using var run = verify.CreateCommand();
        run.CommandText = "SELECT completion_status FROM analysis_run";
        Assert.Equal("Incomplete", run.ExecuteScalar());
        Guid incompleteRunId = application.ListAnalysisRuns(summary.Id).Single().Run.RunId;
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => application.AssessEvidenceChange(
            summary.Id, incompleteRunId, "E1", EvidenceChangeKind.Modified, []));
        Assert.Equal("RESEARCH_RUN_INCOMPLETE", error.Message);
        FollowUpException followUpError = Assert.Throws<FollowUpException>(() => application.StartFollowUp(
            summary.Id, participant.Id.Value, incompleteRunId,
            maxFollowUpRounds: null, maxQuestionsPerRound: null, now: At));
        Assert.Equal("RUN_INCOMPLETE", followUpError.Code);
        using var questions = verify.CreateCommand();
        questions.CommandText = "SELECT COUNT(*) FROM question";
        Assert.Equal(0L, questions.ExecuteScalar());
    }

    private static string[] ReadCandidateIds(string rawJson)
    {
        using var document = JsonDocument.Parse(rawJson);
        return document.RootElement.GetProperty("draft").GetProperty("candidateOffenses")
            .EnumerateArray().Select(candidate => candidate.GetProperty("candidateId").GetString()!).ToArray();
    }

    private static string ReadLegalConclusion(string rawJson)
    {
        using var document = JsonDocument.Parse(rawJson);
        return document.RootElement.GetProperty("draft").GetProperty("legalConclusion").GetString()!;
    }

    private static string NewDirectory(string name) =>
        Path.Combine(Path.GetTempPath(), $"judicial3-loop5-{name}-" + Guid.NewGuid().ToString("N"));
}
