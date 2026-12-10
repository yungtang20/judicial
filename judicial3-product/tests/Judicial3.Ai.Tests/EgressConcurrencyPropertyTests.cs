using FsCheck;
using FsCheck.Fluent;
using Judicial3.Ai;
using Judicial3.Privacy;
using Xunit;
using FluentGen = FsCheck.Fluent.Gen;

namespace Judicial3.Ai.Tests;

/// <summary>
/// Egress 一次性語意併發屬性（SEC-DEC-20261114-01 的可執行對應物，TLA+ 小模型見 docs/audit-20261211/tla）：
/// 票據 Consume 與預覽 Claim 在任意平行嘗試次數下都恰成功一次，其餘皆拒絕。
/// </summary>
public sealed class EgressConcurrencyPropertyTests
{
    private sealed class StubClient : IAiClient
    {
        public string ProviderName => EgressProviders.Gemini;
        public Task<AiResult> GenerateAnalysisAsync(string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken) =>
            Task.FromResult(new AiResult("{}", model, "in", "out", null, null));
        public Task<AiResult> GenerateQuestionsAsync(string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken) =>
            Task.FromResult(new AiResult("{}", model, "in", "out", null, null));
    }

    private sealed class InMemoryKeys : IAiKeyProvider
    {
        public string? Key = "test-key";
        public void Save(string name, string secret) => Key = secret;
        public string? Load(string name) => Key;
        public bool Clear(string name) { Key = null; return true; }
    }

    private static EgressTicket NewTicket(Guid caseId) => new()
    {
        CaseId = caseId.ToString("D"),
        DataClass = EgressDataClasses.Analysis,
        Provider = EgressProviders.Gemini,
        Model = "test-model",
        Stance = EgressStance.Synthetic,
        PayloadSha256 = new string('A', 64),
        MappingSha256 = new string('B', 64),
        SystemPromptSha256 = new string('C', 64),
        ScopeSha256 = new string('D', 64),
        ConfirmedAt = DateTimeOffset.UtcNow,
    };

    private static int ParallelAttempts(int attempts, Func<bool> attempt)
    {
        using var gate = new ManualResetEventSlim(false);
        var tasks = Enumerable.Range(0, attempts).Select(_ => Task.Run(() =>
        {
            gate.Wait();
            try { return attempt() ? 1 : 0; }
            catch (InvalidOperationException) { return 0; }
            catch (AiUnavailableException) { return 0; }
        })).ToArray();
        gate.Set();
        return Task.WhenAll(tasks).GetAwaiter().GetResult().Sum();
    }

    [Fact]
    public void TicketConsumeSucceedsExactlyOnceUnderParallelAttempts()
    {
        var gen = FluentGen.Choose(2, 32);
        Check.QuickThrowOnFailure(Prop.ForAll(Arb.ToArbitrary(gen), attempts =>
        {
            var ticket = NewTicket(Guid.NewGuid());
            int successes = ParallelAttempts(attempts, () => { ticket.Consume(); return true; });
            return successes == 1 && ticket.IsConsumed;
        }));
    }

    [Fact]
    public void TicketConsumeSequentialReplayAlwaysRejectedAfterFirst()
    {
        var gen = FluentGen.Choose(2, 20);
        Check.QuickThrowOnFailure(Prop.ForAll(Arb.ToArbitrary(gen), attempts =>
        {
            var ticket = NewTicket(Guid.NewGuid());
            ticket.Consume();
            for (int i = 1; i < attempts; i++)
            {
                try { ticket.Consume(); return false; }
                catch (InvalidOperationException) { }
            }
            return ticket.IsConsumed;
        }));
    }

    [Fact]
    public void PreviewClaimSucceedsExactlyOnceUnderParallelAttempts()
    {
        var gen = FluentGen.Choose(2, 16);
        Check.QuickThrowOnFailure(Prop.ForAll(Arb.ToArbitrary(gen), attempts =>
        {
            Guid caseId = Guid.NewGuid();
            var gateway = new AiGateway(new InMemoryKeys(), new PrivacyGateway(caseId), new StubClient(),
                caseId.ToString("D"), syntheticOnly: true);
            var prepared = gateway.PrepareAnalysis("test-model", "虛構案情文字",
                [new ParticipantHint("虛構甲", "Victim", Guid.NewGuid())], "指令",
                new HashSet<string>(StringComparer.Ordinal) { "案情" });
            var store = new EgressPreviewStore();
            Guid previewId = store.Register(caseId.ToString("D"), 1, prepared,
                EgressDataClasses.Analysis, EgressProviders.Gemini, "digest", new Dictionary<string, Guid>());
            int successes = ParallelAttempts(attempts, () =>
            {
                store.Claim(caseId.ToString("D"), 1, previewId, prepared.Preview.PayloadSha256,
                    prepared.Context.MappingSha256, EgressDataClasses.Analysis,
                    EgressProviders.Gemini, prepared.Model, "digest");
                return true;
            });
            return successes == 1 && store.PendingCount == 0;
        }));
    }
}
