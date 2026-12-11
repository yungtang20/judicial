using System.Text.Json;

namespace Judicial3.Legal;

/// <summary>
/// Contract for calling the standalone legal-skill provider (ADR-0013).
/// The provider (legal-skills) is the single authority for legal rules and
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

    /// <summary>Mirrors the provider <c>lst_police_review</c> tool (CLI <c>police-review</c>).</summary>
    Task<JsonElement> PoliceReviewAsync(JsonElement input, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("PoliceReviewAsync is not implemented by this client.");

    /// <summary>Mirrors the provider <c>lst_police_powers_review</c> tool (CLI <c>police-powers-review</c>).</summary>
    Task<JsonElement> PolicePowersReviewAsync(JsonElement input, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("PolicePowersReviewAsync is not implemented by this client.");

    /// <summary>Mirrors the provider <c>lst_fraud_amount_review</c> tool (CLI <c>fraud-amount-review</c>).</summary>
    Task<JsonElement> FraudAmountReviewAsync(JsonElement input, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("FraudAmountReviewAsync is not implemented by this client.");

    /// <summary>Mirrors the provider <c>lst_fraud_confession_review</c> tool (CLI <c>fraud-confession-review</c>).</summary>
    Task<JsonElement> FraudConfessionReviewAsync(JsonElement input, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("FraudConfessionReviewAsync is not implemented by this client.");

    /// <summary>Mirrors the provider <c>lst_money_laundering_review</c> tool (CLI <c>money-laundering-review</c>).</summary>
    Task<JsonElement> MoneyLaunderingReviewAsync(JsonElement input, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("MoneyLaunderingReviewAsync is not implemented by this client.");

    /// <summary>Mirrors the provider <c>lst_account_provision_review</c> tool (CLI <c>account-provision-review</c>).</summary>
    Task<JsonElement> AccountProvisionReviewAsync(JsonElement input, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("AccountProvisionReviewAsync is not implemented by this client.");

    /// <summary>Mirrors the provider <c>lst_follow_harassment_review</c> tool (CLI <c>follow-harassment-review</c>).</summary>
    Task<JsonElement> FollowHarassmentReviewAsync(JsonElement input, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("FollowHarassmentReviewAsync is not implemented by this client.");

    /// <summary>Mirrors the provider <c>lst_domestic_violence_order_review</c> tool (CLI <c>domestic-violence-order-review</c>).</summary>
    Task<JsonElement> DomesticViolenceOrderReviewAsync(JsonElement input, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("DomesticViolenceOrderReviewAsync is not implemented by this client.");

    /// <summary>Mirrors the provider <c>lst_sexual_harassment_review</c> tool (CLI <c>sexual-harassment-review</c>).</summary>
    Task<JsonElement> SexualHarassmentReviewAsync(JsonElement input, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("SexualHarassmentReviewAsync is not implemented by this client.");

    /// <summary>Mirrors the provider <c>lst_drug_use_observation_review</c> tool (CLI <c>drug-use-observation-review</c>).</summary>
    Task<JsonElement> DrugUseObservationReviewAsync(JsonElement input, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("DrugUseObservationReviewAsync is not implemented by this client.");

    /// <summary>Mirrors the provider <c>lst_judgment_verify</c> tool (CLI <c>judgment-verify</c>).</summary>
    Task<JsonElement> JudgmentVerifyAsync(string jid, string court, string quote, JsonElement response, JsonElement later = default, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("JudgmentVerifyAsync is not implemented by this client.");

    /// <summary>Mirrors the provider <c>lst_law_history</c> tool (CLI <c>law-history</c>).</summary>
    Task<JsonElement> LawHistoryAsync(string sourceId, JsonElement response, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("LawHistoryAsync is not implemented by this client.");

    /// <summary>Mirrors the provider <c>lst_law_history_coverage</c> tool (CLI <c>law-history-coverage</c>).</summary>
    Task<JsonElement> LawHistoryCoverageAsync(string snapshot, string knowledge, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("LawHistoryCoverageAsync is not implemented by this client.");

    /// <summary>Mirrors the provider <c>lst_police_coverage</c> tool (CLI <c>police-coverage</c>).</summary>
    Task<JsonElement> PoliceCoverageAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("PoliceCoverageAsync is not implemented by this client.");
}
