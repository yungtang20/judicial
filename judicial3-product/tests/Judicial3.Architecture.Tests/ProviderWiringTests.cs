using System.Text.Json;
using Judicial3.Application;
using Judicial3.Application.LegalResearch;
using Judicial3.Composition;
using Judicial3.Domain;
using Judicial3.Legal;
using Xunit;

namespace Judicial3.Architecture.Tests;

/// <summary>
/// ADR-0013 後續接線：provider analyze / interview-replay / law-lookup
/// 經 CaseApplication 門面呼叫，輸入映射與摘要解析以錄製替身驗證。
/// 全部輸入為合成虛構案件。
/// </summary>
public sealed class ProviderWiringTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 4, 9, 0, 0, TimeSpan.FromHours(8));
    private const string SourceText = "虛構：甲向乙借款並約定還款；乙主張甲自始詐欺，雙方對借款當時意圖有爭議。";

    [Fact]
    public void Analyze_MapsCaseAndSummarizesProviderPayload()
    {
        var fake = new RecordingClient
        {
            AnalyzePayload = Json("""{"legal_conclusion":"WITHHELD","field_use_permitted":false,"offense_activation":{"pack_id":"FRAUD_DEBT"},"candidate_charges":[{"name":"詐欺罪（研究候選）","legal_conclusion":"WITHHELD","elements_satisfied_count":1,"elements_missing_count":2,"is_charge_recommended":false}],"element_links":[{},{},{}],"trace":{"edges":[{}, {}, {}]}}"""),
        };
        (CaseApplication app, CaseSummary summary, SourceRecord source, Participant participant) = Setup(fake);

        ProviderAnalyzeResult result = app.AnalyzeWithProvider(summary.Id, source.Revision, participant.Id);

        JsonElement sent = fake.AnalyzeInput!.Value;
        Assert.Equal("SYNTHETIC", sent.GetProperty("data_class").GetString());
        Assert.Equal($"TEST-{summary.Id.Value:N}", sent.GetProperty("case_id").GetString());
        Assert.Equal("SUSPECT", sent.GetProperty("participants")[0].GetProperty("role").GetString());
        Assert.Equal(SourceText, sent.GetProperty("facts")[0].GetProperty("text").GetString());
        Assert.Equal("F1", sent.GetProperty("evidence")[0].GetProperty("fact_ids")[0].GetString());
        Assert.Equal("WITHHELD", result.LegalConclusion);
        Assert.False(result.FieldUsePermitted);
        Assert.Equal("FRAUD_DEBT", result.PackId);
        ProviderChargeSummary charge = Assert.Single(result.CandidateCharges);
        Assert.Equal(1, charge.ElementsSatisfied);
        Assert.Equal(2, charge.ElementsMissing);
        Assert.False(charge.IsChargeRecommended);
        Assert.Equal(3, result.ElementLinksCount);
        Assert.Equal(3, result.TraceEdgesCount);
    }

    [Fact]
    public void Analyze_NullClient_ThrowsNotConfiguredSentinel()
    {
        (CaseApplication app, CaseSummary summary, SourceRecord source, Participant participant) = Setup(null);

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => app.AnalyzeWithProvider(summary.Id, source.Revision, participant.Id));

        Assert.Equal(ProviderResearchApplication.NotConfiguredCode, ex.Message);
    }

    [Fact]
    public void Replay_PairsStoredAnswersWithGeneratedQuestionIds()
    {
        var fake = new RecordingClient();
        fake.ReplayPayloads.Enqueue(Json("""{"legal_conclusion":"WITHHELD","offense_activation":{"pack_id":"FRAUD_DEBT"},"candidate_charges":[{}],"turns":[{"action":"ASK","tracking_status":"ACTIVE","questions":[{"question_id":"Q-TEST-1"},{"question_id":"Q-TEST-2"}]}]}"""));
        fake.ReplayPayloads.Enqueue(Json("""{"legal_conclusion":"WITHHELD","offense_activation":{"pack_id":"FRAUD_DEBT"},"candidate_charges":[{}],"turns":[{"action":"ASK","tracking_status":"ACTIVE","questions":[{"question_id":"Q-TEST-1"}]},{"action":"ANSWER","tracking_status":"ACTIVE","answered_question_id":"Q-TEST-1","answer_classification":"RECORDED"}]}"""));
        (CaseApplication app, CaseSummary summary, SourceRecord source, Participant participant) = Setup(fake);
        QuestionRecord question = app.AddOpeningQuestion(
            summary.Id, participant.Id, "虛構問題一", "要件補強",
            [new SourceReference(source.Id, source.Revision, 0, 1)], At);
        app.ReviewQuestion(summary.Id, question.Id, true);
        app.MarkQuestionAsked(summary.Id, question.Id, At, participant.Id);
        app.RecordAnswer(summary.Id, question.Id, "虛構答案一", At, participant.Id);

        ProviderReplayResult result = app.ReplayWithProvider(summary.Id, source.Revision, participant.Id);

        Assert.Equal(2, fake.ReplayInputs.Count);
        JsonElement secondTurns = fake.ReplayInputs[1].GetProperty("turns");
        Assert.Equal(2, secondTurns.GetArrayLength());
        Assert.Equal("ANSWER", secondTurns[1].GetProperty("action").GetString());
        Assert.Equal("Q-TEST-1", secondTurns[1].GetProperty("question_id").GetString());
        Assert.Equal("虛構答案一", secondTurns[1].GetProperty("answer_text").GetString());
        Assert.Equal(1, result.AnsweredCount);
        Assert.Equal(0, result.UnpairedAnswers);
        Assert.Equal(2, result.GeneratedQuestions);
        Assert.Equal(2, result.TurnsApplied);
    }

    [Fact]
    public void Replay_NoStoredAnswers_SingleAskCall()
    {
        var fake = new RecordingClient();
        fake.ReplayPayloads.Enqueue(Json("""{"legal_conclusion":"WITHHELD","offense_activation":{"pack_id":"FRAUD_DEBT"},"candidate_charges":[],"turns":[{"action":"ASK","tracking_status":"ACTIVE","questions":[{"question_id":"Q-TEST-1"}]}]}"""));
        (CaseApplication app, CaseSummary summary, SourceRecord source, Participant participant) = Setup(fake);

        ProviderReplayResult result = app.ReplayWithProvider(summary.Id, source.Revision, participant.Id);

        Assert.Single(fake.ReplayInputs);
        Assert.Equal(0, result.AnsweredCount);
        Assert.Equal(1, result.GeneratedQuestions);
    }

    [Fact]
    public void LawLookup_MissingSnapshot_ThrowsSentinel()
    {
        (CaseApplication app, _, _, _) = Setup(new RecordingClient());

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => app.LawLookupWithProvider("C0000001", "277", null));

        Assert.Equal(ProviderResearchApplication.SnapshotNotConfiguredCode, ex.Message);
    }

    [Fact]
    public void LawLookup_WithSnapshotFile_ReturnsSummary()
    {
        var fake = new RecordingClient
        {
            LawLookupPayload = Json("""{"status":"SNAPSHOT_RECORD","pcode":"C0000001","law":{"LawName":"中華民國刑法"},"articles":[{"number":"277","label":"第277條","text_sha256":"abc","content":"傷害人之身體或健康者，處五年以下有期徒刑、拘役或五十萬元以下罰金。"}]}"""),
        };
        (CaseApplication app, _, _, _) = Setup(fake);
        string snapshotPath = Path.Combine(Path.GetTempPath(), "judicial3-snapshot-" + Guid.NewGuid().ToString("N") + ".sqlite3");
        File.WriteAllText(snapshotPath, "x");
        try
        {
            ProviderLawLookupResult result = app.LawLookupWithProvider("C0000001", "277", snapshotPath);

            Assert.Equal(snapshotPath, fake.LawLookupCall!.Value.SnapshotPath);
            Assert.Equal("SNAPSHOT_RECORD", result.Status);
            Assert.Equal("中華民國刑法", result.LawName);
            ProviderLawArticle article = Assert.Single(result.Articles);
            Assert.Equal("277", article.Number);
            Assert.Contains("傷害", article.Content);
        }
        finally
        {
            File.Delete(snapshotPath);
        }
    }

    private static (CaseApplication App, CaseSummary Summary, SourceRecord Source, Participant Participant) Setup(
        RecordingClient? client)
    {
        string directory = Path.Combine(Path.GetTempPath(), "judicial3-provider-wiring-" + Guid.NewGuid().ToString("N"));
        var application = CaseHost.OpenOrCreate(directory, client);
        CaseSummary summary = application.CreateCase(At, "虛構接線測試案件");
        SourceRecord source = application.AppendSource(summary.Id, 0, SourceText, At);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Suspect, []);
        return (application, summary, source, participant);
    }

    private static JsonElement Json(string text)
    {
        using JsonDocument document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    private sealed class RecordingClient : ILegalSkillClient
    {
        public JsonElement? AnalyzeInput { get; private set; }
        public List<JsonElement> ReplayInputs { get; } = [];
        public Queue<JsonElement> ReplayPayloads { get; } = [];
        public (string SnapshotPath, string Pcode, string? Article)? LawLookupCall { get; private set; }
        public JsonElement AnalyzePayload { get; init; }
        public JsonElement LawLookupPayload { get; init; }

        public Task<JsonElement> AnalyzeAsync(JsonElement syntheticCase, CancellationToken cancellationToken = default)
        {
            AnalyzeInput = syntheticCase.Clone();
            return Task.FromResult(AnalyzePayload);
        }

        public Task<JsonElement> InterviewReplayAsync(JsonElement replayInput, CancellationToken cancellationToken = default)
        {
            ReplayInputs.Add(replayInput.Clone());
            return Task.FromResult(ReplayPayloads.Dequeue());
        }

        public Task<JsonElement> LawLookupAsync(string snapshotPath, string pcode, string? article = null, CancellationToken cancellationToken = default)
        {
            LawLookupCall = (snapshotPath, pcode, article);
            return Task.FromResult(LawLookupPayload);
        }

        public Task<JsonElement> VerifySourceAsync(string sourceId, JsonElement response, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<JsonElement> PublicCatalogAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
