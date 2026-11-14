using Judicial3.Ai;
using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Ai.Tests;

// Q2/Q6/Q7 決定的 seam：AI Gateway（出站唯一協調入口）。
// IAiClient 兩真 adapter（Gemini/Nvidia）＋ Fake ＝ 真 seam。
public sealed class AiGatewayTests
{
    private const string CaseText = "李小明轉帳給王大明 500 元。";
    private static readonly ParticipantHint[] Hints =
    [
        new("李小明", "Victim", Guid.NewGuid()),
        new("王大明", "Suspect", Guid.NewGuid()),
    ];

    private sealed class FakeAiClient : IAiClient
    {
        public int Calls;
        public SanitizedPayload? LastPayload;
        public string ReplyJson = "{\"candidates\":[{\"offense\":\"詐欺\",\"status\":\"unknown\",\"basisQuotes\":[],\"reasonsFor\":\"\",\"reasonsAgainst\":\"\"}],\"evidenceGaps\":[],\"requiresHumanReview\":true}";
        public Exception? Throw;

        public async Task<AiResult> GenerateAnalysisAsync(string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken)
        {
            Calls++;
            LastPayload = payload;
            if (Throw is not null) throw Throw;
            await Task.CompletedTask;
            return new AiResult(ReplyJson, model, "in", "out", null, null);
        }

        public Task<AiResult> GenerateQuestionsAsync(string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class InMemoryKeys : IAiKeyProvider
    {
        public string? Key = "test-key";
        public void Save(string name, string secret) => Key = secret;
        public string? Load(string name) => Key;
        public bool Clear(string name) { Key = null; return true; }
    }

    private static (AiGateway Gateway, FakeAiClient Client, InMemoryKeys Keys, PrivacyGateway Privacy) Fixture(
        ApprovalBaseline? baseline = null, bool syntheticOnly = true, Guid? caseId = null)
    {
        var keys = new InMemoryKeys();
        var client = new FakeAiClient();
        Guid resolvedCaseId = caseId ?? Guid.NewGuid();
        var privacy = new PrivacyGateway(resolvedCaseId, baseline);
        return (new AiGateway(keys, privacy, client, resolvedCaseId.ToString("D"), syntheticOnly), client, keys, privacy);
    }

    [Fact]
    public async Task SyntheticStanceGoesThroughFakeProviderAndDraftIsRestored()
    {
        var (gateway, client, _, _) = Fixture(); // syntheticOnly: true（預設）
        var draft = await gateway.GenerateAnalysisAsync("test-model", CaseText, Hints, "指令");
        Assert.Equal(1, client.Calls);
        Assert.DoesNotContain("李小明", client.LastPayload!.Text);
        Assert.DoesNotContain("王大明", client.LastPayload.Text);
        Assert.Equal(client.ReplyJson, draft.RestoredDraft); // provider 未回 token 時還原為原文 no-op
        Assert.Equal("test-model", draft.Model);
    }

    [Fact]
    public async Task EgressDraftCarriesDeterministicMappingSha256()
    {
        var (gateway, _, _, privacy) = Fixture();
        var (_, context) = privacy.BuildPayload(CaseText, Hints);
        var draft = await gateway.GenerateAnalysisAsync("test-model", CaseText, Hints, "指令");
        Assert.Equal(context.MappingSha256, draft.MappingSha256);
        Assert.Matches("^[0-9A-F]{64}$", draft.MappingSha256);
    }

    [Fact]
    public async Task RealCaseStanceWithoutBaselineIsBlockedBeforeAnyProviderCall()
    {
        var (gateway, client, _, _) = Fixture(baseline: null, syntheticOnly: false);
        await Assert.ThrowsAsync<AiUnavailableException>(() =>
            gateway.GenerateAnalysisAsync("test-model", CaseText, Hints, "指令"));
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task RealCaseStanceWithFormalBaselinePassesPolicyGate()
    {
        // T01 合法核准態：欄位齊全（Formal）＋允許類別非空＋未過期
        var baseline = new ApprovalBaseline("核准-001", "主管", new HashSet<string> { "姓名", "案情" }, "v1", "hash", DateOnly.FromDateTime(DateTime.Today.AddDays(30)), "日誌一年");
        var (gateway, client, _, _) = Fixture(baseline, syntheticOnly: false);
        var draft = await gateway.GenerateAnalysisAsync("test-model", CaseText, Hints, "指令");
        Assert.Equal(1, client.Calls);
        Assert.Equal(baseline, gateway.PrivacyBaseline);
        _ = draft;
    }

    [Fact]
    public async Task RealCaseStanceWithExpiredBaselineIsBlocked()
    {
        var baseline = ApprovalBaseline.AgencyApprovedSkeleton(DateOnly.FromDateTime(DateTime.Today.AddDays(-1)));
        var (gateway, client, _, _) = Fixture(baseline, syntheticOnly: false);
        await Assert.ThrowsAsync<AiUnavailableException>(() =>
            gateway.GenerateAnalysisAsync("test-model", CaseText, Hints, "指令"));
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task MissingKeyIsBlockedBeforeAnyProviderCall()
    {
        var (gateway, client, keys, _) = Fixture();
        keys.Key = null;
        await Assert.ThrowsAsync<AiUnavailableException>(() =>
            gateway.GenerateAnalysisAsync("test-model", CaseText, Hints, "指令"));
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task ProviderFailureYieldsNoDraftAtAll()
    {
        var (gateway, client, _, _) = Fixture();
        client.Throw = new AiUnavailableException("HTTP 500", 500);
        await Assert.ThrowsAsync<AiUnavailableException>(() =>
            gateway.GenerateAnalysisAsync("test-model", CaseText, Hints, "指令"));
        Assert.Equal(1, client.Calls); // 重試由 provider adapter 負責；gateway 上拋例外，呼叫端拿不到任何草稿
    }

    [Fact]
    public async Task ProviderReplyContainingTokensIsRestoredToOriginalNames()
    {
        var (gateway, client, _, privacy) = Fixture();
        var (payload, context) = privacy.BuildPayload(CaseText, Hints);
        client.ReplyJson = string.Concat("{\"candidates\":[{\"offense\":\"詐欺\",\"status\":\"unknown\",\"basisQuotes\":[",
            System.Text.Json.JsonSerializer.Serialize(context.Mapping.Keys.First()),
            "],\"reasonsFor\":\"\",\"reasonsAgainst\":\"\"}],\"evidenceGaps\":[],\"requiresHumanReview\":true}");
        var draft = await gateway.GenerateAnalysisAsync("test-model", CaseText, Hints, "指令");
        Assert.Contains("李小明", draft.RestoredDraft);
        Assert.DoesNotContain("[P-", draft.RestoredDraft);
    }
}
