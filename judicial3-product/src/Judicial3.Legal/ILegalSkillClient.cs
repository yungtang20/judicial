using System.Text.Json;

namespace Judicial3.Legal;

/// <summary>
/// Contract for calling the standalone legal-skill provider (ADR-0013).
/// The provider (datasys) is the single authority for legal rules and
/// catalogs; this product only consumes its results through this interface.
/// Implementations MUST fail closed: provider errors propagate to the
/// caller and are never replaced with locally invented results.
/// Returned payloads are the provider's own JSON (synthetic-data research
/// output; legal conclusions remain WITHHELD).
/// </summary>
public interface ILegalSkillClient
{
    /// <summary>Mirrors the provider <c>lst_analyze</c> tool (CLI <c>analyze</c>).</summary>
    Task<JsonElement> AnalyzeAsync(JsonElement syntheticCase, CancellationToken cancellationToken = default);

    /// <summary>Mirrors the provider <c>lst_interview_replay</c> tool (CLI <c>interview-replay</c>).</summary>
    Task<JsonElement> InterviewReplayAsync(JsonElement replayInput, CancellationToken cancellationToken = default);

    /// <summary>
    /// Mirrors the provider <c>lst_law_lookup</c> tool (CLI <c>law-lookup</c>).
    /// A payload whose <c>status</c> is not <c>SNAPSHOT_RECORD</c> means not found.
    /// </summary>
    Task<JsonElement> LawLookupAsync(string snapshotPath, string pcode, string? article = null, CancellationToken cancellationToken = default);

    /// <summary>Mirrors the provider <c>lst_verify_source</c> tool (CLI <c>verify-source</c>).</summary>
    Task<JsonElement> VerifySourceAsync(string sourceId, JsonElement response, CancellationToken cancellationToken = default);

    /// <summary>
    /// Mirrors the provider <c>lst_public_catalog</c> tool: the merged
    /// <c>lst-public-research-sources/v1</c> envelope. Callers parse it with
    /// <c>PublicSourceCatalog.Parse</c> so the same integrity contract applies.
    /// </summary>
    Task<JsonElement> PublicCatalogAsync(CancellationToken cancellationToken = default);
}
