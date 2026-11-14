using Judicial3.Ai;
using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Ai.Tests;

/// <summary>
/// T11：逐案逐類別一次性出站授權記帳（case:<caseId>:egress-auth:<dataClass>）。
/// 人工確認 UI/E2E 由 T11 票負責；這裡只鎖記帳 seam 的行為。
/// </summary>
public sealed class EgressAuthorizationTests
{
    private const string CaseId = "11111111-2222-3333-4444-555555555555";
    private const string OtherCaseId = "99999999-8888-7777-6666-555555555555";
    private static readonly DateTimeOffset ApprovedAt = new(2026, 11, 14, 0, 0, 0, TimeSpan.Zero);

    private sealed class Recording : IEgressAuthorizationStore
    {
        public readonly Dictionary<string, DateTimeOffset> Written = new(StringComparer.Ordinal);

        public bool IsClassAuthorized(string caseId, string dataClass) =>
            Written.ContainsKey(EgressAuthorizationKeys.SettingKey(caseId, dataClass));

        public void RecordAuthorization(string caseId, string dataClass, DateTimeOffset approvedAt) =>
            Written[EgressAuthorizationKeys.SettingKey(caseId, dataClass)] = approvedAt;
    }

    private sealed class StubKeys : IAiKeyProvider
    {
        public string? Key = "test-key";
        public void Save(string name, string secret) => Key = secret;
        public string? Load(string name) => Key;
        public bool Clear(string name) { Key = null; return true; }
    }

    private sealed class StubClient : IAiClient
    {
        public int Calls;

        public Task<AiResult> GenerateAnalysisAsync(string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new AiResult(
                "{\"candidates\":[],\"evidenceGaps\":[],\"requiresHumanReview\":true}", model, "in", "out", null, null));
        }

        public Task<AiResult> GenerateQuestionsAsync(string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new AiResult(
                "{\"questions\":[],\"requiresHumanReview\":true}", model, "in", "out", null, null));
        }
    }

    private sealed class AuthorizedWhen(IEgressAuthorizationStore inner, bool authorized) : IEgressAuthorizationStore
    {
        public bool IsClassAuthorized(string caseId, string dataClass) => authorized;

        public void RecordAuthorization(string caseId, string dataClass, DateTimeOffset approvedAt) =>
            inner.RecordAuthorization(caseId, dataClass, approvedAt);
    }

    private static (AiGateway Gateway, StubClient Client, IEgressAuthorizationStore Auth) Fixture(bool authorized, out Recording recording)
    {
        Recording backing = new();
        var keys = new StubKeys();
        var client = new StubClient();
        var baseline = new ApprovalBaseline("核准-001", "主管", new HashSet<string> { "姓名", "案情" }, "v1", "hash", DateOnly.FromDateTime(DateTime.Today.AddDays(30)), "日誌一年");
        var privacy = new PrivacyGateway(Guid.NewGuid(), baseline);
        IEgressAuthorizationStore gate = new AuthorizedWhen(backing, authorized);
        recording = backing;
        return (new AiGateway(keys, privacy, client, CaseId, syntheticOnly: false, authorizations: gate), client, gate);
    }

    // ---- 記帳 -------------------------------------------------------------

    [Fact]
    public void RecordingAuthorizationMakesTheSameCaseClassAuthorized()
    {
        Recording backing = new();
        SystemSettingEgressAuthorizationStore store = new(
            key => backing.Written.TryGetValue(key, out var at) ? at.ToString("O") : null,
            (key, value) => backing.Written[key] = DateTimeOffset.Parse(value));

        Assert.False(store.IsClassAuthorized(CaseId, "analysis"));
        store.RecordAuthorization(CaseId, "analysis", ApprovedAt);
        Assert.True(store.IsClassAuthorized(CaseId, "analysis"));
    }

    [Fact]
    public void RecordingAuthorizationIsIdempotentFirstApprovalWins()
    {
        Recording backing = new();
        SystemSettingEgressAuthorizationStore store = new(
            key => backing.Written.TryGetValue(key, out var at) ? at.ToString("O") : null,
            (key, value) => backing.Written[key] = DateTimeOffset.Parse(value));

        store.RecordAuthorization(CaseId, "analysis", ApprovedAt);
        DateTimeOffset later = ApprovedAt.AddDays(1);
        store.RecordAuthorization(CaseId, "analysis", later);
        Assert.Equal(ApprovedAt, backing.Written[EgressAuthorizationKeys.SettingKey(CaseId, "analysis")]); // 第一次核准時間保留，第二次不覆寫
    }

    [Fact]
    public void AuthorizationIsScopedToCaseAndDataClass()
    {
        Recording backing = new();
        SystemSettingEgressAuthorizationStore store = new(
            key => backing.Written.TryGetValue(key, out var at) ? at.ToString("O") : null,
            (key, value) => backing.Written[key] = DateTimeOffset.Parse(value));

        store.RecordAuthorization(CaseId, "analysis", ApprovedAt);
        Assert.True(store.IsClassAuthorized(CaseId, "analysis"));
        Assert.False(store.IsClassAuthorized(OtherCaseId, "analysis")); // 別案不繼承
        Assert.False(store.IsClassAuthorized(CaseId, "questions"));     // 別分類不繼承
    }

    // ---- 查帳：已授權同案同類別免逐次 -------------------------------

    [Fact]
    public async Task AuthorizedClassEgressesWithoutReconfirming()
    {
        var (gateway, client, auth) = Fixture(authorized: true, out _);
        await gateway.GenerateAnalysisAsync("test-model", "真實案件文字", Array.Empty<ParticipantHint>(), "指令");
        Assert.Equal(1, client.Calls);
        Assert.True(auth.IsClassAuthorized(CaseId, "analysis"));
    }

    [Fact]
    public async Task UnauthorizedClassIsRejectedBeforeAnyProviderCall()
    {
        var (gateway, client, _) = Fixture(authorized: false, out _);
        await Assert.ThrowsAsync<AiUnavailableException>(() =>
            gateway.GenerateAnalysisAsync("test-model", "真實案件文字", Array.Empty<ParticipantHint>(), "指令"));
        Assert.Equal(0, client.Calls); // 擋在 provider 呼叫之前
    }

    // ---- 未授權回退逐次：一個分類授權不影響另一分類 -----------------------

    [Fact]
    public async Task AuthorizingOneClassDoesNotFreeAnotherClass()
    {
        Recording backing = new();
        var client = new StubClient();
        var baseline = new ApprovalBaseline("核准-001", "主管", new HashSet<string> { "姓名", "案情" }, "v1", "hash", DateOnly.FromDateTime(DateTime.Today.AddDays(30)), "日誌一年");
        var privacy = new PrivacyGateway(Guid.NewGuid(), baseline);
        var gateway = new AiGateway(new StubKeys(), privacy, client, CaseId, syntheticOnly: false, authorizations: backing);

        await Assert.ThrowsAsync<AiUnavailableException>(() =>
            gateway.GenerateAnalysisAsync("test-model", "真實案件文字", Array.Empty<ParticipantHint>(), "指令"));

        backing.RecordAuthorization(CaseId, "analysis", ApprovedAt);
        await gateway.GenerateAnalysisAsync("test-model", "真實案件文字", Array.Empty<ParticipantHint>(), "指令");
        Assert.Equal(1, client.Calls);

        await Assert.ThrowsAsync<AiUnavailableException>(() =>
            gateway.GenerateQuestionsAsync("test-model", "真實案件文字", Array.Empty<ParticipantHint>(), "指令"));
        Assert.Equal(1, client.Calls); // questions 未授權仍不放行
    }
}