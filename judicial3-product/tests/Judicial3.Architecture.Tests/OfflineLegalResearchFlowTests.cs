using System.Text.Json;
using System.Text.Json.Nodes;
using Judicial3.Application;
using Judicial3.Application.LegalResearch;
using Judicial3.Composition;
using Judicial3.Domain;
using Judicial3.Legal;
using Judicial3.Legal.Catalog;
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
        var application = CaseHost.OpenOrCreate(directory, new FixtureCatalogStubClient());
        CaseSummary summary = application.CreateCase(At, "虛構詐欺債務離線研究");
        SourceRecord source = application.AppendSource(summary.Id, 0,
            "虛構：甲向乙借款並約定還款；乙主張甲自始詐欺，雙方對借款當時意圖有爭議。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構乙", ParticipantRole.Victim, []);

        OfflineLegalResearchResult result = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, At);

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
    public void MissingPublicSourceAndVersionNeverBecomeVerified()
    {
        string directory = NewDirectory("missing-source");
        var application = CaseHost.OpenOrCreate(directory, new MinimalCatalogStubClient());
        CaseSummary summary = application.CreateCase(At, "虛構缺法源研究");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構：主張詐欺但法源快照不完整。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);

        OfflineLegalResearchResult result = application.RunOfflineResearch(
            summary.Id, source.Revision, participant.Id, At);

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
    public void QuestionBatchFailureRollsBackEntireOfflineResearch()
    {
        string directory = NewDirectory("question-failure");
        var application = CaseHost.OpenOrCreate(directory, new FixtureCatalogStubClient());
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
            summary.Id, source.Revision, participant.Id, At));

        // I-12 合併交易語意：任一步失敗，run／操作／問句／meta 全部回滾，不留孤兒紀錄。
        using var verify = new SqliteConnection($"Data Source={database};Mode=ReadOnly;Pooling=False");
        verify.Open();
        using var operation = verify.CreateCommand();
        operation.CommandText = "SELECT COUNT(*) FROM ai_operation";
        Assert.Equal(0L, operation.ExecuteScalar());
        using var run = verify.CreateCommand();
        run.CommandText = "SELECT COUNT(*) FROM analysis_run";
        Assert.Equal(0L, run.ExecuteScalar());
        using var questions = verify.CreateCommand();
        questions.CommandText = "SELECT COUNT(*) FROM question";
        Assert.Equal(0L, questions.ExecuteScalar());
    }

    private static string ReadLegalConclusion(string rawJson)
    {
        using var document = JsonDocument.Parse(rawJson);
        return document.RootElement.GetProperty("draft").GetProperty("legalConclusion").GetString()!;
    }

    private static string NewDirectory(string name) =>
        Path.Combine(Path.GetTempPath(), $"judicial3-loop5-{name}-" + Guid.NewGuid().ToString("N"));

    // Provider stub：catalog 只含 C0000001:13，驗證一律不通過（matches_catalog=false）。
    private sealed class MinimalCatalogStubClient : ILegalSkillClient
    {
        public Task<JsonElement> AnalyzeAsync(JsonElement syntheticCase, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<JsonElement> InterviewReplayAsync(JsonElement replayInput, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<JsonElement> LawLookupAsync(string snapshotPath, string pcode, string? article = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<JsonElement> VerifySourceAsync(string sourceId, JsonElement response, CancellationToken cancellationToken = default)
        {
            using var document = JsonDocument.Parse("""{"matches_catalog":false}""");
            return Task.FromResult(document.RootElement.Clone());
        }

        public Task<JsonElement> PublicCatalogAsync(CancellationToken cancellationToken = default)
        {
            const string text = "行為人對於構成犯罪之事實，明知並有意使其發生者，為故意。";
            string json = $$"""
                {"schema":"lst-public-research-sources/v1","scope":"RESEARCH_ONLY_NOT_LEGAL_REVIEWED",
                "observed_at_local_date":"2026-12-04","catalog_updated_on":"2026-12-04",
                "history_and_effective_dates":"NOT_VERIFIED","sources":[{
                  "id":"C0000001:13","kind":"STATUTE","name":"中華民國刑法第13條",
                  "url":"https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0000001&flno=13",
                  "text":"{{text}}","provenance":"SYNTHETIC_TEST",
                  "text_sha256":"{{PublicSourceCatalog.ComputeTextSha256(text)}}",
                  "event_date_applicability":"NOT_VERIFIED"
                }]}
                """;
            using var document = JsonDocument.Parse(json);
            return Task.FromResult(document.RootElement.Clone());
        }
    }

    // Fixture stub：catalog 來自測試 Fixtures/public-catalog（合併 envelope），
    // 驗證一律回傳 matches_catalog=false，保留既有流程測試的未驗證斷言語意。
    private sealed class FixtureCatalogStubClient : ILegalSkillClient
    {
        public Task<JsonElement> AnalyzeAsync(JsonElement syntheticCase, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<JsonElement> InterviewReplayAsync(JsonElement replayInput, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<JsonElement> LawLookupAsync(string snapshotPath, string pcode, string? article = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<JsonElement> VerifySourceAsync(string sourceId, JsonElement response, CancellationToken cancellationToken = default)
        {
            using var document = JsonDocument.Parse("""{"matches_catalog":false}""");
            return Task.FromResult(document.RootElement.Clone());
        }

        public Task<JsonElement> PublicCatalogAsync(CancellationToken cancellationToken = default)
        {
            string publicDir = Path.Combine(AppContext.BaseDirectory, "Fixtures", "public-catalog");
            JsonObject? header = null;
            var sources = new JsonArray();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string path in Directory.EnumerateFiles(publicDir, "*.json").OrderBy(p => p, StringComparer.Ordinal))
            {
                using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
                if (document.RootElement.GetProperty("schema").GetString() != PublicSourceCatalog.ExpectedSchema)
                {
                    continue;
                }

                header ??= JsonNode.Parse(document.RootElement.GetRawText())!.AsObject();
                foreach (JsonElement entry in document.RootElement.GetProperty("sources").EnumerateArray())
                {
                    string id = entry.GetProperty("id").GetString()!;
                    if (seen.Add(id))
                    {
                        sources.Add(JsonNode.Parse(entry.GetRawText()));
                    }
                }
            }

            header!["sources"] = sources;
            return Task.FromResult(JsonDocument.Parse(header.ToJsonString()).RootElement.Clone());
        }
    }
}
