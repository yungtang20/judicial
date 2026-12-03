namespace Judicial3.Legal.Sources;

/// <summary>
/// Official law/order feed definitions and fixed status vocabulary. Mirrors the Python
/// research pipeline; imports are never legal review and applicability stays unverified.
/// </summary>
public static class LawSourcesContract
{
    public const string ImportedStatus = "IMPORTED_NOT_LEGALLY_REVIEWED";
    public const string DiffStatus = "DIFF_NOT_LEGALLY_REVIEWED";
    public const string ImpactStatus = "IMPACT_SCREEN_NOT_LEGAL_REVIEW";
    public const string UnchangedSourceBytes = "UNCHANGED_SOURCE_BYTES";
    public const string CandidateRequiresReview = "CANDIDATE_REQUIRES_REVIEW";
    public const string EventDateApplicability = "NOT_VERIFIED";
    public const string HumanReviewRequired = "HUMAN_REVIEW_REQUIRED";
    public const long MaxFeedZipBytes = 64L * 1024 * 1024;
    public const long MaxMemberBytes = 160L * 1024 * 1024;
}

public sealed class LawSourcesException : Exception
{
    public LawSourcesException(string code) : base(code) => Code = code;

    public LawSourcesException(string code, string detail) : base(code + ": " + detail) => Code = code;

    public string Code { get; }
}

public sealed record LawDataset(string Member, string Url, IReadOnlyList<string> Levels);

public static class LawDatasets
{
    public static LawDataset Law { get; } = new(
        "ChLaw.json",
        "https://law.moj.gov.tw/api/ch/law/json",
        new[] { "憲法", "法律" });

    public static LawDataset Order { get; } = new(
        "ChOrder.json",
        "https://law.moj.gov.tw/api/ch/order/json",
        new[] { "命令" });

    public static IReadOnlyList<LawDataset> All { get; } = new[] { Law, Order };
}