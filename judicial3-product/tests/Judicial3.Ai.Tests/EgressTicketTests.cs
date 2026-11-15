using Judicial3.Ai;
using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Ai.Tests;

/// <summary>
/// SEC-DEC-20261114-01：每一次外傳——虛構或真實——都必須先預覽並由人工確認。
/// 確認以一次性票據（<see cref="EgressTicket"/>）表達，綁定立場／案件／用途／供應商／模型／
/// 載荷雜湊／對照表雜湊，用後即失效；沒有「同案同類別曾確認即自動放行」的記帳，
/// 也沒有「虛構立場免確認」的旁路。
/// </summary>
public sealed class EgressTicketTests
{
    private const string CaseText = "李小明轉帳給王大明 500 元。";
    private static readonly ParticipantHint[] Hints =
    [
        new("李小明", "Victim", Guid.NewGuid()),
        new("王大明", "Suspect", Guid.NewGuid()),
    ];
    private static readonly IReadOnlySet<string> DeclaredClasses = new HashSet<string>(StringComparer.Ordinal) { "姓名", "案情" };

    private sealed class StubClient : IAiClient
    {
        public int Calls;
        public SanitizedPayload? LastPayload;

        public string ProviderName => EgressProviders.Gemini;

        public Task<AiResult> GenerateAnalysisAsync(string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken)
        {
            Calls++;
            LastPayload = payload;
            return Task.FromResult(new AiResult("{}", model, "in", "out", null, null));
        }

        public Task<AiResult> GenerateQuestionsAsync(string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken)
        {
            Calls++;
            LastPayload = payload;
            return Task.FromResult(new AiResult("{}", model, "in", "out", null, null));
        }
    }

    private sealed class InMemoryKeys : IAiKeyProvider
    {
        public string? Key = "test-key";
        public void Save(string name, string secret) => Key = secret;
        public string? Load(string name) => Key;
        public bool Clear(string name) { Key = null; return true; }
    }

    /// <summary>核准待補欄位（缺文號／條款雜湊）但範圍明列、未過期的真實案件 baseline。</summary>
    private static ApprovalBaseline PendingBaseline() =>
        ApprovalBaseline.AgencyApprovedSkeleton(
            DateOnly.FromDateTime(DateTime.Today.AddDays(30)),
            new HashSet<string> { "姓名", "案情" },
            new HashSet<string> { EgressDataClasses.Analysis, EgressDataClasses.Questions },
            new HashSet<string> { EgressProviders.Gemini });

    private static (AiGateway Gateway, StubClient Client) Fixture(ApprovalBaseline? baseline, bool syntheticOnly, Guid? sharedCaseId = null)
    {
        Guid caseId = sharedCaseId ?? Guid.NewGuid();
        var client = new StubClient();
        var gateway = new AiGateway(new InMemoryKeys(), new PrivacyGateway(caseId, baseline), client, caseId.ToString("D"), syntheticOnly);
        return (gateway, client);
    }

    private static EgressTicket TicketFor(PreparedEgress prepared, AiGateway gateway, string dataClass,
        string? caseId = null, EgressStance? stance = null) => new()
    {
        CaseId = caseId ?? prepared.Context.CaseId.ToString("D"),
        DataClass = dataClass,
        Provider = gateway.Provider,
        Model = prepared.Model,
        Stance = stance ?? gateway.Stance,
        PayloadSha256 = prepared.Preview.PayloadSha256,
        MappingSha256 = prepared.Context.MappingSha256,
        SystemPromptSha256 = PrivacyGateway.ComputePayloadSha256(prepared.SystemPrompt),
        ScopeSha256 = EgressTicket.ComputeScopeSha256(prepared.Preview.Scope),
        ConfirmedAt = new DateTimeOffset(2026, 11, 14, 9, 0, 0, TimeSpan.Zero),
    };

    /// <summary>改一個字元，讓雜湊不再對應原本的載荷。</summary>
    private static string Tamper(string hex) => (hex[0] != 'A' ? 'A' : 'B') + hex[1..];

    [Fact]
    public void QuestionPromptUsesOneTimeTargetsWithoutPersistentParticipantIds()
    {
        var privacy = new PrivacyGateway(Guid.NewGuid(), PendingBaseline());
        var first = QuestionPrompt.Prepare(privacy, Hints);
        var second = QuestionPrompt.Prepare(privacy, Hints);

        Assert.Contains("Victim", first.Text);
        Assert.Contains("Suspect", first.Text);
        Assert.DoesNotContain("{{roleLines}}", first.Text);
        foreach (var participant in Hints)
        {
            Assert.DoesNotContain(participant.ParticipantId.ToString("D"), first.Text);
            Assert.DoesNotContain(participant.Name, first.Text);
            string token = Assert.Single(first.Targets, t => t.Value == participant.ParticipantId).Key;
            Assert.Contains(token, first.Text);
            Assert.DoesNotContain(token, second.Text);
        }
    }

    // ---- 正向：預覽 → 確認 → 送出 -------------------------------------------

    [Fact]
    public async Task ConfirmedTicketSendsExactlyOnceAndIsConsumed()
    {
        var (gateway, client) = Fixture(PendingBaseline(), syntheticOnly: false);

        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        Assert.NotEmpty(prepared.Preview.PendingApprovalFields); // 缺件只在預覽揭露，不是硬閘
        Assert.Equal(EgressStance.Real, gateway.Stance);
        var ticket = TicketFor(prepared, gateway, EgressDataClasses.Analysis);

        var draft = await gateway.SendAnalysisAsync(prepared, ticket);

        Assert.Equal(1, client.Calls);
        Assert.True(ticket.IsConsumed);
        Assert.Equal(prepared.Payload.Text, client.LastPayload!.Text);
        Assert.DoesNotContain("李小明", draft.SanitizedText);
        Assert.Equal(prepared.Context.MappingSha256, draft.MappingSha256);
    }

    [Fact]
    public async Task QuestionsEgressUsesItsOwnDataClass()
    {
        var (gateway, client) = Fixture(PendingBaseline(), syntheticOnly: false);

        var prepared = gateway.PrepareQuestions("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var ticket = TicketFor(prepared, gateway, EgressDataClasses.Questions);

        await gateway.SendQuestionsAsync(prepared, ticket);

        Assert.Equal(1, client.Calls);
        Assert.True(ticket.IsConsumed);
    }

    [Fact]
    public async Task SyntheticEgressAlsoRequiresAPreviewedTicket()
    {
        // 漏洞回歸：虛構立場不得跳過逐次票據（原 SyntheticPreparedEgressNeedsNoTicket 已移除）。
        var (gateway, client) = Fixture(baseline: null, syntheticOnly: true);

        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        Assert.Equal(PolicyDecision.AllowSynthetic, prepared.Preview.Decision);

        var ex = await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(prepared, null));
        Assert.Equal(0, client.Calls);

        await gateway.SendAnalysisAsync(prepared, TicketFor(prepared, gateway, EgressDataClasses.Analysis));
        Assert.Equal(1, client.Calls);
        Assert.Contains("預覽", ex.Message);
    }

    [Theory]
    [InlineData("NVIDIA", "test-model", "original")]
    [InlineData("Gemini", "other-model", "original")]
    [InlineData("Gemini", "test-model", "changed")]
    public void PreviewCannotBeClaimedAfterProviderModelOrParticipantsChange(string provider, string model, string participants)
    {
        var (gateway, client) = Fixture(PendingBaseline(), syntheticOnly: false);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var store = new EgressPreviewStore();
        string caseId = prepared.Context.CaseId.ToString("D");
        var id = store.Register(caseId, 1, prepared, EgressDataClasses.Analysis, "Gemini", "original", new Dictionary<string, Guid>());

        Assert.Throws<AiUnavailableException>(() => store.Claim(caseId, 1, id, prepared.Preview.PayloadSha256,
            prepared.Context.MappingSha256, EgressDataClasses.Analysis, provider, model, participants));
        Assert.Throws<AiUnavailableException>(() => store.Claim(caseId, 1, id, prepared.Preview.PayloadSha256,
            prepared.Context.MappingSha256, EgressDataClasses.Analysis, "Gemini", "test-model", "original"));
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public void MatchingPreviewCanBeClaimedOnlyOnce()
    {
        var (gateway, _) = Fixture(PendingBaseline(), syntheticOnly: false);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var store = new EgressPreviewStore();
        string caseId = prepared.Context.CaseId.ToString("D");
        var id = store.Register(caseId, 1, prepared, EgressDataClasses.Analysis, "Gemini", "original", new Dictionary<string, Guid>());

        Assert.Equal(prepared, store.Claim(caseId, 1, id, prepared.Preview.PayloadSha256,
            prepared.Context.MappingSha256, EgressDataClasses.Analysis, "Gemini", "test-model", "original").Prepared);
        Assert.Throws<AiUnavailableException>(() => store.Claim(caseId, 1, id, prepared.Preview.PayloadSha256,
            prepared.Context.MappingSha256, EgressDataClasses.Analysis, "Gemini", "test-model", "original"));
    }

    [Fact]
    public void CancelledPreviewCannotBeClaimed()
    {
        var (gateway, client) = Fixture(PendingBaseline(), syntheticOnly: false);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var store = new EgressPreviewStore();
        string caseId = prepared.Context.CaseId.ToString("D");
        var id = store.Register(caseId, 1, prepared, EgressDataClasses.Analysis, "Gemini", "original", new Dictionary<string, Guid>());
        store.Cancel(caseId, id);
        Assert.Throws<AiUnavailableException>(() => store.Claim(caseId, 1, id, prepared.Preview.PayloadSha256,
            prepared.Context.MappingSha256, EgressDataClasses.Analysis, "Gemini", "test-model", "original"));
        Assert.Equal(0, client.Calls);
    }

    private sealed class AdjustableTimeProvider : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void ExpiredPreviewCannotBeClaimedOrCallProvider()
    {
        var (gateway, client) = Fixture(PendingBaseline(), syntheticOnly: false);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var clock = new AdjustableTimeProvider();
        var store = new EgressPreviewStore(TimeSpan.FromMinutes(10), clock);
        string caseId = prepared.Context.CaseId.ToString("D");
        var id = store.Register(caseId, 1, prepared, EgressDataClasses.Analysis, "Gemini", "original", new Dictionary<string, Guid>());
        clock.Now = clock.Now.AddMinutes(10);

        Assert.Throws<AiUnavailableException>(() => store.Claim(caseId, 1, id, prepared.Preview.PayloadSha256,
            prepared.Context.MappingSha256, EgressDataClasses.Analysis, "Gemini", "test-model", "original"));
        Assert.Equal(0, client.Calls);
    }

    // ---- 負向：無票據／票據不符／重用 ---------------------------------------

    [Fact]
    public async Task RealCaseSendWithoutTicketIsRejectedBeforeProviderCall()
    {
        var (gateway, client) = Fixture(PendingBaseline(), syntheticOnly: false);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);

        var ex = await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(prepared, null));

        Assert.Contains("預覽", ex.Message);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task ChangedSystemPromptCannotUseTheOriginalPreviewTicket()
    {
        var (gateway, client) = Fixture(PendingBaseline(), syntheticOnly: false);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "原指令", DeclaredClasses);
        var ticket = TicketFor(prepared, gateway, EgressDataClasses.Analysis);

        await Assert.ThrowsAsync<AiUnavailableException>(() =>
            gateway.SendAnalysisAsync(prepared with { SystemPrompt = "修改後指令" }, ticket));
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public void PreviewSnapshotsCallerSuppliedDataClasses()
    {
        var (gateway, _) = Fixture(PendingBaseline(), syntheticOnly: false);
        var classes = new HashSet<string> { "姓名", "案情" };
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", classes);

        classes.Remove("案情");

        Assert.Contains("案情", prepared.Preview.Scope.DataClasses);
    }

    [Fact]
    public async Task ChangedDataClassesCannotUseTheOriginalPreviewTicket()
    {
        var (gateway, client) = Fixture(PendingBaseline(), syntheticOnly: false);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var ticket = TicketFor(prepared, gateway, EgressDataClasses.Analysis);
        var changedScope = prepared.Preview.Scope with { DataClasses = new HashSet<string> { "姓名" } };
        var changedPreview = prepared.Preview with { Scope = changedScope };

        await Assert.ThrowsAsync<AiUnavailableException>(() =>
            gateway.SendAnalysisAsync(prepared with { Preview = changedPreview }, ticket));
        Assert.Equal(0, client.Calls);
    }


    [Fact]
    public async Task ScopePurposeMustMatchTheRequestedOperation()
    {
        var (gateway, client) = Fixture(PendingBaseline(), syntheticOnly: false);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var changedScope = prepared.Preview.Scope with { Purpose = EgressDataClasses.Questions };
        var changed = prepared with { Preview = prepared.Preview with { Scope = changedScope } };
        var ticket = TicketFor(changed, gateway, EgressDataClasses.Analysis);

        await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(changed, ticket));
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public void ConcurrentConsumptionPermitsOnlyOneCaller()
    {
        var (gateway, _) = Fixture(PendingBaseline(), syntheticOnly: false);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var ticket = TicketFor(prepared, gateway, EgressDataClasses.Analysis);
        int successes = 0;

        Parallel.For(0, 1000, _ =>
        {
            try { ticket.Consume(); Interlocked.Increment(ref successes); }
            catch (InvalidOperationException) { }
        });

        Assert.Equal(1, successes);
    }

    [Fact]
    public async Task TamperedPayloadHashIsRejectedBeforeProviderCall()
    {
        var (gateway, client) = Fixture(PendingBaseline(), syntheticOnly: false);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        EgressTicket valid = TicketFor(prepared, gateway, EgressDataClasses.Analysis);
        var ticket = new EgressTicket
        {
            CaseId = valid.CaseId,
            DataClass = valid.DataClass,
            Provider = valid.Provider,
            Model = valid.Model,
            Stance = valid.Stance,
            PayloadSha256 = Tamper(valid.PayloadSha256),
            SystemPromptSha256 = valid.SystemPromptSha256,
            ScopeSha256 = valid.ScopeSha256,
            MappingSha256 = valid.MappingSha256,
            ConfirmedAt = valid.ConfirmedAt,
        };

        var ex = await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(prepared, ticket));

        Assert.Contains("PayloadSha256", ex.Message);
        Assert.False(ticket.IsConsumed);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task TamperedMappingHashIsRejectedBeforeProviderCall()
    {
        var (gateway, client) = Fixture(PendingBaseline(), syntheticOnly: false);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        EgressTicket valid = TicketFor(prepared, gateway, EgressDataClasses.Analysis);
        var ticket = new EgressTicket
        {
            CaseId = valid.CaseId,
            DataClass = valid.DataClass,
            Provider = valid.Provider,
            Model = valid.Model,
            Stance = valid.Stance,
            PayloadSha256 = valid.PayloadSha256,
            SystemPromptSha256 = valid.SystemPromptSha256,
            ScopeSha256 = valid.ScopeSha256,
            MappingSha256 = Tamper(valid.MappingSha256),
            ConfirmedAt = valid.ConfirmedAt,
        };

        var ex = await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(prepared, ticket));

        Assert.Contains("MappingSha256", ex.Message);
        Assert.False(ticket.IsConsumed);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task TicketForAnotherCaseIsRejectedBeforeProviderCall()
    {
        var (gateway, client) = Fixture(PendingBaseline(), syntheticOnly: false);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var ticket = TicketFor(prepared, gateway, EgressDataClasses.Analysis, Guid.NewGuid().ToString("D"));

        var ex = await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(prepared, ticket));

        Assert.Contains("CaseId", ex.Message);
        Assert.False(ticket.IsConsumed);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task TicketForAnotherDataClassIsRejectedBeforeProviderCall()
    {
        var (gateway, client) = Fixture(PendingBaseline(), syntheticOnly: false);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var ticket = TicketFor(prepared, gateway, EgressDataClasses.Questions);

        var ex = await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(prepared, ticket));

        Assert.Contains("DataClass", ex.Message);
        Assert.False(ticket.IsConsumed);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task TicketForTheWrongStanceIsRejectedBeforeProviderCall()
    {
        var (gateway, client) = Fixture(PendingBaseline(), syntheticOnly: false);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var ticket = TicketFor(prepared, gateway, EgressDataClasses.Analysis, stance: EgressStance.Synthetic);

        var ex = await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.SendAnalysisAsync(prepared, ticket));

        Assert.Contains("立場", ex.Message);
        Assert.False(ticket.IsConsumed);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task ReusedTicketIsRejectedAndProviderIsNotCalledAgain()
    {
        var (gateway, client) = Fixture(PendingBaseline(), syntheticOnly: false);
        var prepared = gateway.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        var ticket = TicketFor(prepared, gateway, EgressDataClasses.Analysis);

        await gateway.SendAnalysisAsync(prepared, ticket); // 第一次：恰好一次 provider 呼叫
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => gateway.SendAnalysisAsync(prepared, ticket));

        Assert.Contains("只能使用一次", ex.Message);
        Assert.Equal(1, client.Calls);
    }

    [Fact]
    public async Task RebuiltPayloadIsNeverAuthorizedByAStalePreviewTicket()
    {
        // 兩個 gateway 各自假名化：新 gateway 重建同一案情會產生新的 token（新載荷雜湊），
        // 舊預覽票據對應的是「舊載荷」，對重建載荷的送出必須被拒（fail-closed）。
        Guid sharedCase = Guid.NewGuid();
        var (gatewayA, _) = Fixture(PendingBaseline(), syntheticOnly: false, sharedCase);
        var (gatewayB, client) = Fixture(PendingBaseline(), syntheticOnly: false, sharedCase);

        var preparedA = gatewayA.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        EgressTicket ticket = TicketFor(preparedA, gatewayA, EgressDataClasses.Analysis);

        // gatewayB 重建載荷：token 不同 → 與票據綁定的 PayloadSha256／MappingSha256 不符。
        var preparedB = gatewayB.PrepareAnalysis("test-model", CaseText, Hints, "指令", DeclaredClasses);
        Assert.NotEqual(ticket.PayloadSha256, preparedB.Preview.PayloadSha256);

        var ex = await Assert.ThrowsAsync<AiUnavailableException>(() =>
            gatewayB.SendAnalysisAsync(preparedB, ticket));

        Assert.Contains("PayloadSha256", ex.Message);
        Assert.False(ticket.IsConsumed);
        Assert.Equal(0, client.Calls);
    }
}
