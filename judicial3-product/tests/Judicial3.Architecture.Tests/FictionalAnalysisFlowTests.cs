using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Judicial3.Ai;
using Judicial3.Composition;
using Judicial3.Domain;
using Judicial3.Storage;
using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Architecture.Tests;

public sealed class FictionalAnalysisFlowTests
{
    private sealed class FictionalClient : IAiClient
    {
        public string ProviderName => EgressProviders.Gemini;
        public int Calls { get; private set; }
        public string? SentText { get; private set; }
        public Task<AiResult> GenerateAnalysisAsync(string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken)
        {
            Calls++;
            SentText = payload.Text;
            const string output = """
                {"requiresHumanReview":true,"candidates":[{"offense":"虛構候選","status":"unknown","reasonsFor":"待查","reasonsAgainst":"不能排除其他可能","elements":[{"element":"虛構要件","status":"Unknown","inference":"SourceMissing","support":"","against":"","basisQuotes":[]}]}],"evidenceGaps":[{"category":"ObjectiveTrace","text":"核對交易紀錄"}]}
                """;
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload.Text)));
            return Task.FromResult(new AiResult(output, model, hash, new string('B', 64), null, null));
        }
        public Task<AiResult> GenerateQuestionsAsync(string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    [Fact]
    public async Task FictionalCaseRequiresConfirmedPreviewAndPersistsAnAuditableDraft()
    {
        string dir = Path.Combine(Path.GetTempPath(), "judicial3-fictional-integration-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var application = CaseHost.OpenOrCreate(dir);
        var caseId = application.CreateCase(DateTimeOffset.UtcNow, "完全虛構案件").Id;
        const string text = "虛構甲付款後未收到商品，賣家身分與原因尚待查證。";
        var source = application.AppendSource(caseId, 0, text, DateTimeOffset.UtcNow);
        var participant = application.AddParticipant(caseId, "虛構甲", ParticipantRole.Victim, []);
        var keys = new InMemoryAiKeyProvider();
        keys.Save("ai-api-key", "test-only");
        var client = new FictionalClient();
        var gateway = new AiGateway(keys, new PrivacyGateway(caseId.Value), client, caseId.Value.ToString("D"), syntheticOnly: true);
        var prepared = gateway.PrepareAnalysis("fixture-model", source.Text,
            [new ParticipantHint(participant.Name, "Victim", participant.Id.Value)], "僅輸出測試草稿");
        await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(prepared, null));
        Assert.Equal(0, client.Calls);

        var ticket = new EgressTicket
        {
            CaseId = caseId.Value.ToString("D"), DataClass = EgressDataClasses.Analysis,
            Provider = EgressProviders.Gemini, Model = prepared.Model, Stance = EgressStance.Synthetic,
            PayloadSha256 = prepared.Preview.PayloadSha256, MappingSha256 = prepared.Context.MappingSha256,
            SystemPromptSha256 = PrivacyGateway.ComputePayloadSha256(prepared.SystemPrompt),
            ScopeSha256 = EgressTicket.ComputeScopeSha256(prepared.Preview.Scope), ConfirmedAt = DateTimeOffset.UtcNow
        };
        string audit = JsonSerializer.Serialize(EgressAuditSummary.From(prepared, caseId.Value.ToString("D"), EgressStance.Synthetic),
            new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        Assert.DoesNotContain("虛構甲", audit);
        var operation = application.BeginAiOperation(caseId, source.Revision, "AnalysisGenerate", audit, null, null, null, "fixture", prepared.Model, DateTimeOffset.UtcNow);
        var draft = await gateway.SendAnalysisAsync(prepared, ticket);
        Assert.Equal(1, client.Calls);
        Assert.DoesNotContain("虛構甲", client.SentText);
        var parsed = AnalysisContract.Parse(draft.RestoredDraft, source.Text);
        Assert.True(parsed.RequiresHumanReview);
        Assert.Equal("unknown", Assert.Single(parsed.Candidates).Status);
        var candidate = parsed.Candidates[0];
        var element = Assert.Single(candidate.Elements);
        var run = application.AddAnalysisRun(caseId, source.Revision, "fixture", prepared.Model, operation.InputDigest, null,
            operation.OperationId, true, draft.RestoredDraft,
            [new AnalysisElementInput(candidate.Offense, element.Element, element.Support, element.Against, ElementStatus.Unknown, ElementInference.SourceMissing, [])],
            [new AnalysisGapInput(GapCategory.ObjectiveTrace, "核對交易紀錄")], DateTimeOffset.UtcNow);
        Assert.Equal("Completed", SourceStore.OpenExisting(Path.Combine(dir, "development.sqlite3")).GetAiOperation(operation.OperationId)!.Status);
        Assert.Equal(run.RunId, Assert.Single(application.ListAnalysisRuns(caseId)).Run.RunId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => gateway.SendAnalysisAsync(prepared, ticket));
        Assert.Equal(1, client.Calls);
    }

    [Fact]
    public void MultiSourceQuoteBindsToItsActualSourceAndRevision()
    {
        var older = new SourceRecord(SourceId.New(), "第一段：佯稱退款。", 1, DateTimeOffset.UtcNow);
        var newer = new SourceRecord(SourceId.New(), "第二段：操作自動櫃員機。", 2, DateTimeOffset.UtcNow);

        SourceReference? reference = SourceQuoteLocator.Locate([older, newer], "佯稱退款");

        Assert.NotNull(reference);
        Assert.Equal(older.Id, reference.SourceId);
        Assert.Equal(1, reference.Revision);
        Assert.Equal("佯稱退款", reference.ExtractFrom(older));
    }

    [Fact]
    public void MultiSourceDuplicateBindsToFirstSourceAndMissingReturnsNull()
    {
        var older = new SourceRecord(SourceId.New(), "相同陳述", 1, DateTimeOffset.UtcNow);
        var newer = new SourceRecord(SourceId.New(), "相同陳述", 2, DateTimeOffset.UtcNow);

        Assert.Equal(older.Id, SourceQuoteLocator.Locate([older, newer], "相同陳述")?.SourceId);
        Assert.Null(SourceQuoteLocator.Locate([older, newer], "不存在的引文"));
    }
}
