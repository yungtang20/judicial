using System.Text.Json;
using Judicial3.Ai;
using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Ai.Tests;

// Q2/Q6/Q7 決定的 seam：AI Gateway（出站唯一協調入口）。
// IAiClient 兩真 adapter（Gemini/Nvidia）＋ Fake ＝ 真 seam。
// SEC-DEC-20261114-01：虛構與真實立場都只有 prepare → 人工確認 → send 一條路徑。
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

        public string ProviderName { get; set; } = EgressProviders.Gemini;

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

    private static readonly IReadOnlySet<string> DeclaredClasses = new HashSet<string>(StringComparer.Ordinal) { "姓名", "案情" };

    private static ApprovalBaseline ApprovedBaseline(
        string[]? dataClasses = null, string[]? purposes = null, string[]? providers = null, int expiresInDays = 30) => new(
        "核准-001", "主管", new HashSet<string>(dataClasses ?? ["姓名", "案情"], StringComparer.Ordinal), "v1", "hash",
        DateOnly.FromDateTime(DateTime.Today.AddDays(expiresInDays)), "日誌一年")
    {
        AllowedPurposes = new HashSet<string>(purposes ?? [EgressDataClasses.Analysis, EgressDataClasses.Questions], StringComparer.Ordinal),
        AllowedProviders = new HashSet<string>(providers ?? [EgressProviders.Gemini], StringComparer.Ordinal),
    };

    private static (AiGateway Gateway, FakeAiClient Client, InMemoryKeys Keys, PrivacyGateway Privacy) Fixture(
        ApprovalBaseline? baseline = null, bool syntheticOnly = false, Guid? caseId = null, string provider = EgressProviders.Gemini)
    {
        var keys = new InMemoryKeys();
        var client = new FakeAiClient { ProviderName = provider };
        Guid resolvedCaseId = caseId ?? Guid.NewGuid();
        var privacy = new PrivacyGateway(resolvedCaseId, baseline);
        return (new AiGateway(keys, privacy, client, resolvedCaseId.ToString("D"), syntheticOnly), client, keys, privacy);
    }

    private static EgressTicket TicketFor(PreparedEgress prepared, AiGateway gateway, string dataClass,
        string? provider = null, string? model = null, EgressStance? stance = null) => new()
    {
        CaseId = prepared.Context.CaseId.ToString("D"),
        DataClass = dataClass,
        Provider = provider ?? EgressProviders.Gemini,
        Model = model ?? prepared.Model,
        Stance = stance ?? gateway.Stance,
        PayloadSha256 = prepared.Preview.PayloadSha256,
        MappingSha256 = prepared.Context.MappingSha256,
        SystemPromptSha256 = PrivacyGateway.ComputePayloadSha256(prepared.SystemPrompt),
        ScopeSha256 = EgressTicket.ComputeScopeSha256(prepared.Preview.Scope),
        ConfirmedAt = DateTimeOffset.Now,
    };

    [Fact]
    public void TransientKeyDoesNotSurviveProviderRecreation()
    {
        var session = new InMemoryAiKeyProvider();
        session.Save("ai-api-key", "temporary-key");

        Assert.Equal("temporary-key", session.Load("ai-api-key"));
        Assert.Null(new InMemoryAiKeyProvider().Load("ai-api-key"));
    }

    [Fact]
    public void GatewayStanceDefaultsToRealCase()
    {
        var (gateway, _, _, _) = Fixture();
        Assert.Equal(EgressStance.Real, gateway.Stance);
        Assert.Equal(EgressProviders.Gemini, gateway.Provider);

        var (syntheticGateway, _, _, _) = Fixture(syntheticOnly: true);
        Assert.Equal(EgressStance.Synthetic, syntheticGateway.Stance);
    }

    [Fact]
    public void ClientWithoutProviderNameIsRejected()
    {
        var keys = new InMemoryKeys();
        var client = new FakeAiClient { ProviderName = "  " };
        var privacy = new PrivacyGateway(Guid.NewGuid(), null);
        Assert.Throws<ArgumentException>(() => new AiGateway(keys, privacy, client, Guid.NewGuid().ToString("D")));
    }

    [Fact]
    public async Task SyntheticStanceGoesThroughFakeProviderAndDraftIsRestored()
    {
        var (gateway, client, _, _) = Fixture(syntheticOnly: true);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);

        var draft = await gateway.SendAnalysisAsync(prepared, TicketFor(prepared, gateway, EgressDataClasses.Analysis));

        Assert.Equal(1, client.Calls);
        Assert.DoesNotContain("李小明", client.LastPayload!.Text);
        Assert.DoesNotContain("王大明", client.LastPayload.Text);
        Assert.Equal(client.ReplyJson, draft.RestoredDraft); // provider 未回 token 時還原為原文 no-op
        Assert.Equal("test-model", draft.Model);
    }

    [Fact]
    public async Task SyntheticStanceStillRequiresAPreviewedTicket()
    {
        // 漏洞回歸：syntheticOnly 不得成為免除逐次確認的旁路。
        var (gateway, client, _, _) = Fixture(syntheticOnly: true);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);

        var ex = await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(prepared, null));

        Assert.Contains("預覽", ex.Message);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task SyntheticStanceRejectsAProviderOutsideTheTestAllowlist()
    {
        var (gateway, client, _, _) = Fixture(syntheticOnly: true, provider: "SomeOtherProvider");
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var ticket = TicketFor(prepared, gateway, EgressDataClasses.Analysis, provider: "SomeOtherProvider");

        var ex = await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(prepared, ticket));

        Assert.Contains("供應商", ex.Message);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task EgressDraftCarriesDeterministicMappingSha256()
    {
        var (gateway, _, _, privacy) = Fixture(syntheticOnly: true);
        var (_, context) = privacy.BuildPayload(CaseText, Hints);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);

        var draft = await gateway.SendAnalysisAsync(prepared, TicketFor(prepared, gateway, EgressDataClasses.Analysis));

        Assert.Equal(context.MappingSha256, draft.MappingSha256);
        Assert.Matches("^[0-9A-F]{64}$", draft.MappingSha256);
    }

    [Fact]
    public async Task RealCaseStanceWithoutBaselineIsBlockedBeforeAnyProviderCall()
    {
        var (gateway, client, _, _) = Fixture(baseline: null);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);

        await Assert.ThrowsAsync<AiUnavailableException>(() =>
            gateway.SendAnalysisAsync(prepared, TicketFor(prepared, gateway, EgressDataClasses.Analysis)));
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task RealCaseStanceWithFormalBaselinePassesPolicyGate()
    {
        var baseline = ApprovedBaseline();
        var (gateway, client, _, _) = Fixture(baseline);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);

        var draft = await gateway.SendAnalysisAsync(prepared, TicketFor(prepared, gateway, EgressDataClasses.Analysis));

        Assert.Equal(1, client.Calls);
        Assert.Equal(baseline, gateway.PrivacyBaseline);
        Assert.Equal("test-model", draft.Model);
    }

    [Fact]
    public async Task RevokedProviderAfterPreviewBlocksBeforeProviderCall()
    {
        var allowed = new HashSet<string> { EgressProviders.Gemini };
        var baseline = ApprovedBaseline() with { AllowedProviders = allowed };
        var (gateway, client, _, _) = Fixture(baseline);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var ticket = TicketFor(prepared, gateway, EgressDataClasses.Analysis);
        Assert.Equal(PolicyDecision.AllowApproved, prepared.Preview.Decision);
        allowed.Clear();

        await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(prepared, ticket));
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task RealCaseStanceWithExpiredBaselineIsBlocked()
    {
        var baseline = ApprovedBaseline(expiresInDays: -1);
        var (gateway, client, _, _) = Fixture(baseline);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);

        await Assert.ThrowsAsync<AiUnavailableException>(() =>
            gateway.SendAnalysisAsync(prepared, TicketFor(prepared, gateway, EgressDataClasses.Analysis)));
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task ProviderOrPurposeOutsideApprovedScopeIsBlockedBeforeAnyProviderCall()
    {
        // 核准僅涵蓋 Gemini 的分析；NVIDIA 或問句生成都必須在 provider 呼叫前擋下。
        var baseline = ApprovedBaseline(
            purposes: [EgressDataClasses.Analysis], providers: [EgressProviders.Gemini]);
        var (gateway, client, _, _) = Fixture(baseline);

        var analysis = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        await gateway.SendAnalysisAsync(analysis, TicketFor(analysis, gateway, EgressDataClasses.Analysis));
        var questions = gateway.PrepareQuestions("test-model", CaseText, Hints, "指令", DeclaredClasses);
        await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendQuestionsAsync(questions, TicketFor(questions, gateway, EgressDataClasses.Questions)));

        Assert.Equal(1, client.Calls);

        var (nvidiaGateway, nvidiaClient, _, _) = Fixture(baseline, provider: EgressProviders.Nvidia);
        var viaNvidia = nvidiaGateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var nvidiaTicket = TicketFor(viaNvidia, nvidiaGateway, EgressDataClasses.Analysis, provider: EgressProviders.Nvidia);
        await Assert.ThrowsAsync<AiUnavailableException>(() => nvidiaGateway.SendAnalysisAsync(viaNvidia, nvidiaTicket));
        Assert.Equal(0, nvidiaClient.Calls);
    }

    [Fact]
    public async Task UndeclaredOrOutOfScopeDataClassesAreBlockedBeforeAnyProviderCall()
    {
        var baseline = ApprovedBaseline(dataClasses: ["姓名"]);
        var (gateway, client, _, _) = Fixture(baseline);

        // 未宣告分類＝分類未知
        var undeclared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令");
        Assert.Equal(PolicyDecision.Block, undeclared.Preview.Decision);
        await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(undeclared, TicketFor(undeclared, gateway, EgressDataClasses.Analysis)));

        // 宣告了核准範圍外的分類
        var overScoped = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", new HashSet<string>(StringComparer.Ordinal) { "姓名", "病歷" });
        await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(overScoped, TicketFor(overScoped, gateway, EgressDataClasses.Analysis)));

        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task TicketProviderOrModelMismatchIsRejectedBeforeProviderCall()
    {
        var (gateway, client, _, _) = Fixture(ApprovedBaseline());
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);

        var wrongProvider = TicketFor(prepared, gateway, EgressDataClasses.Analysis, provider: EgressProviders.Nvidia);
        var ex = await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(prepared, wrongProvider));
        Assert.Contains("Provider", ex.Message);
        Assert.False(wrongProvider.IsConsumed);

        var wrongModel = TicketFor(prepared, gateway, EgressDataClasses.Analysis, model: "other-model");
        var modelEx = await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(prepared, wrongModel));
        Assert.Contains("Model", modelEx.Message);
        Assert.False(wrongModel.IsConsumed);

        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task TicketStanceMustMatchGatewayStance()
    {
        var (syntheticGateway, syntheticClient, _, _) = Fixture(syntheticOnly: true);
        var syntheticPrepared = syntheticGateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var realTicket = TicketFor(syntheticPrepared, syntheticGateway, EgressDataClasses.Analysis, stance: EgressStance.Real);
        var ex = await Assert.ThrowsAsync<AiUnavailableException>(() => syntheticGateway.SendAnalysisAsync(syntheticPrepared, realTicket));
        Assert.Contains("立場", ex.Message);
        Assert.False(realTicket.IsConsumed);

        var (gateway, client, _, _) = Fixture(ApprovedBaseline());
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var syntheticTicket = TicketFor(prepared, gateway, EgressDataClasses.Analysis, stance: EgressStance.Synthetic);
        await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(prepared, syntheticTicket));

        Assert.Equal(0, syntheticClient.Calls);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task MissingKeyIsBlockedBeforeAnyProviderCall()
    {
        var (gateway, client, keys, _) = Fixture(syntheticOnly: true);
        keys.Key = null;
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);

        await Assert.ThrowsAsync<AiUnavailableException>(() =>
            gateway.SendAnalysisAsync(prepared, TicketFor(prepared, gateway, EgressDataClasses.Analysis)));
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task ProviderFailureYieldsNoDraftAtAll()
    {
        var (gateway, client, _, _) = Fixture(syntheticOnly: true);
        client.Throw = new AiUnavailableException("HTTP 500", 500);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);

        await Assert.ThrowsAsync<AiUnavailableException>(() =>
            gateway.SendAnalysisAsync(prepared, TicketFor(prepared, gateway, EgressDataClasses.Analysis)));
        Assert.Equal(1, client.Calls);
    }

    [Fact]
    public async Task ProviderReplyContainingTokensIsRestoredToOriginalNames()
    {
        var (gateway, client, _, privacy) = Fixture(syntheticOnly: true);
        var (_, context) = privacy.BuildPayload(CaseText, Hints);
        client.ReplyJson = string.Concat("{\"candidates\":[{\"offense\":\"詐欺\",\"status\":\"unknown\",\"basisQuotes\":[",
            JsonSerializer.Serialize(context.Mapping.Keys.First()),
            "],\"reasonsFor\":\"\",\"reasonsAgainst\":\"\"}],\"evidenceGaps\":[],\"requiresHumanReview\":true}");
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);

        var draft = await gateway.SendAnalysisAsync(prepared, TicketFor(prepared, gateway, EgressDataClasses.Analysis));

        Assert.Contains("李小明", draft.RestoredDraft);
        Assert.DoesNotContain("[P-", draft.RestoredDraft);
    }

    [Fact]
    public void AuditSummaryCarriesScopeAndDigestsButNoPlaintext()
    {
        var (gateway, _, _, _) = Fixture(ApprovedBaseline());
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);

        var summary = EgressAuditSummary.From(prepared, prepared.Context.CaseId.ToString("D"), gateway.Stance);
        string json = JsonSerializer.Serialize(summary);

        Assert.DoesNotContain("李小明", json);
        Assert.DoesNotContain("王大明", json);
        foreach (var token in prepared.Context.Mapping.Keys)
            Assert.DoesNotContain(token, json);
        Assert.DoesNotContain(prepared.SystemPrompt, json);
        Assert.Contains(prepared.Preview.PayloadSha256, json);
        Assert.Contains(EgressDataClasses.Analysis, json);
        Assert.Contains(EgressProviders.Gemini, json);
        Assert.Contains(EgressLimitations.RegisteredNamesOnly, summary.Limitations);
    }
}
