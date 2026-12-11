using System.Text.Json;
using Judicial3.Application;
using Judicial3.Application.LegalResearch;
using Judicial3.Composition;
using Judicial3.Domain;
using Judicial3.Legal;
using Xunit;

namespace Judicial3.Architecture.Tests;

/// <summary>
/// ADR-0013 Phase 3.5：注入 ILegalSkillClient 後，離線研究的來源驗證結果
/// 反映 provider payload；未注入（null）時行為與接線前相同（IsVerified 恆 false）。
/// 全部輸入為合成虛構案件。
/// </summary>
public sealed class OfflineLegalResearchProviderTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 4, 9, 0, 0, TimeSpan.FromHours(8));

    [Fact]
    public void ProviderMatchMarksFoundSourcesVerified()
    {
        var stub = new StubLegalSkillClient(matchesCatalog: true);
        OfflineLegalResearchResult result = RunWith(stub);

        Assert.Contains(result.Sources, source => source.Found && source.IsVerified);
        Assert.Contains(stub.VerifiedSourceIds, id => id.Contains(':'));
        Assert.Equal("WITHHELD", ReadLegalConclusion(result.Run.RawJson));
    }

    [Fact]
    public void ProviderMismatchKeepsSourcesUnverified()
    {
        var stub = new StubLegalSkillClient(matchesCatalog: false);
        OfflineLegalResearchResult result = RunWith(stub);

        Assert.NotEmpty(stub.VerifiedSourceIds);
        Assert.All(result.Sources, source => Assert.False(source.IsVerified));
    }

    private static OfflineLegalResearchResult RunWith(StubLegalSkillClient stub)
    {
        string directory = NewDirectory("provider");
        var application = CaseHost.OpenOrCreate(directory, stub);
        CaseSummary summary = application.CreateCase(At, "虛構詐欺債務離線研究（provider 接線）");
        SourceRecord source = application.AppendSource(summary.Id, 0,
            "虛構：甲向乙借款並約定還款；乙主張甲自始詐欺，雙方對借款當時意圖有爭議。", At);
        Participant participant = application.AddParticipant(summary.Id, "虛構乙", ParticipantRole.Victim, []);

        return application.RunOfflineResearch(summary.Id, source.Revision, participant.Id, At);
    }

    private static string ReadLegalConclusion(string rawJson)
    {
        using var document = JsonDocument.Parse(rawJson);
        return document.RootElement.GetProperty("draft").GetProperty("legalConclusion").GetString()!;
    }

    private static string NewDirectory(string name) =>
        Path.Combine(Path.GetTempPath(), $"judicial3-provider35-{name}-" + Guid.NewGuid().ToString("N"));

    private sealed class StubLegalSkillClient(bool matchesCatalog) : ILegalSkillClient
    {
        public List<string> VerifiedSourceIds { get; } = [];

        public Task<JsonElement> AnalyzeAsync(JsonElement syntheticCase, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<JsonElement> InterviewReplayAsync(JsonElement replayInput, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<JsonElement> LawLookupAsync(string snapshotPath, string pcode, string? article = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<JsonElement> VerifySourceAsync(string sourceId, JsonElement response, CancellationToken cancellationToken = default)
        {
            VerifiedSourceIds.Add(sourceId);
            using var document = JsonDocument.Parse(
                matchesCatalog ? """{"matches_catalog":true}""" : """{"matches_catalog":false}""");
            return Task.FromResult(document.RootElement.Clone());
        }
    }
}
