namespace Judicial3.Domain;

/// <summary>元素級構成要件的涵攝狀態；<see cref="Unknown"/> 表示輸入未載明，不得與「確定不成立」混同。</summary>
public enum ElementStatus { Satisfied, NotSatisfied, Unknown, Disputed }

/// <summary>元素判斷的推論標記：直接引自輸入（須帶逐字引文）／AI 由輸入推得／輸入欠缺。</summary>
public enum ElementInference { ConfirmedFact, AiInference, SourceMissing }

/// <summary>要件所引法條的核驗狀態；未取得凍結快照者一律不得標為 <see cref="Verified"/>。</summary>
public enum LegalVerificationStatus { Verified, LegalSourceUnverified, Failed, Outdated }

/// <summary>法條核驗狀態的落庫字串（DB CHECK 以此為準）。</summary>
public static class LegalVerificationStatusValues
{
    public const string Verified = "VERIFIED";
    public const string LegalSourceUnverified = "LEGAL_SOURCE_UNVERIFIED";

    public static string ToStorageValue(this LegalVerificationStatus status) => status switch
    {
        LegalVerificationStatus.Verified => Verified,
        LegalVerificationStatus.LegalSourceUnverified => LegalSourceUnverified,
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };

    public static LegalVerificationStatus ParseStorageValue(string value) => value switch
    {
        Verified => LegalVerificationStatus.Verified,
        LegalSourceUnverified => LegalVerificationStatus.LegalSourceUnverified,
        _ => throw new InvalidDataException($"Unknown legal verification status '{value}'."),
    };
}

/// <summary>
/// 法條鍵格式：<c>法規全名#條號</c>，可選 <c>#項</c>（例：<c>中華民國刑法#339#1</c>）。
/// 只用於辨識模型主張；是否已核驗仍以凍結 manifest 解析結果為準。
/// </summary>
public static partial class LegalArticleKeyFormat
{
    [System.Text.RegularExpressions.GeneratedRegex(
        @"^[^\s#]{1,60}#[0-9]{1,4}(?:-[0-9]{1,4})?(?:#[0-9]{1,2})?$",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex Pattern();

    public static bool IsWellFormed(string? key) =>
        !string.IsNullOrWhiteSpace(key) && key.Length <= 80 && Pattern().IsMatch(key.Trim());
}

/// <summary>證據缺口三分類：主觀證據、客觀跡證、程序查核。</summary>
public enum GapCategory { SubjectiveEvidence, ObjectiveTrace, ProcedureCheck }

/// <summary>
/// 待落庫的單一構成要件分析輸入。<paramref name="Quotes"/> 是**已由呼叫命令層定位完成**的引文座標
/// （Desktop 以 <c>QuoteLocator</c> 對來源原文定位；任一引文未定位即整批拒收），
/// 儲存層不重做定位，只把座標落庫並在交易內驗證來源存在。
/// <para>
/// <paramref name="ArticleKey"/>／<paramref name="LawVersionId"/> 是呼叫端以凍結 manifest 解析後的結果；
/// 解析不到時 <paramref name="ArticleKey"/> 保留模型原字串、<paramref name="LawVersionId"/> 為
/// <see cref="UnresolvedLawVersionId"/>，且 <paramref name="VerificationStatus"/> 必須是
/// <see cref="LegalVerificationStatus.LegalSourceUnverified"/>。不得以模型字串冒充已核驗條號。
/// </para>
/// <para>
/// <paramref name="FactIds"/> 只放呼叫端確實已結構化的事實；空集合代表「僅來源座標」，
/// 儲存層不得由引文座標自行推導事實連結。
/// </para>
/// </summary>
public sealed record AnalysisElementInput(
    string Offense,
    string Element,
    string Support,
    string Against,
    ElementStatus Status,
    ElementInference Inference,
    IReadOnlyList<SourceReference> Quotes,
    IReadOnlyList<FactId>? FactIds = null,
    string? ArticleKey = null,
    string? LawVersionId = null,
    LegalVerificationStatus VerificationStatus = LegalVerificationStatus.LegalSourceUnverified)
{
    /// <summary>模型未提供條號時的落庫值；不可誤認為已解析的法條鍵。</summary>
    public const string UnspecifiedArticleKey = "（未提供條號）";

    /// <summary>解析不到法源快照時的版本值；不可誤認為任何法規版本日。</summary>
    public const string UnresolvedLawVersionId = "UNRESOLVED";
}

/// <summary>待落庫的證據缺口輸入：查什麼、怎麼查。</summary>
public sealed record AnalysisGapInput(GapCategory Category, string Text);

public enum AnalysisCompletionStatus { Complete, Incomplete }

/// <summary>一次元素級分析 run 的來源修訂綁定與產出摘要（raw JSON 原文保留供追溯）。</summary>
public sealed record AnalysisRunRecord(
    Guid RunId,
    CaseId CaseId,
    long SourceRevision,
    string RuleVersion,
    string ModelVersion,
    string InputDigest,
    string? LegalSourceDigest,
    string? OperationId,
    bool RequiresHumanReview,
    string RawJson,
    DateTimeOffset CreatedAt,
    AnalysisCompletionStatus CompletionStatus = AnalysisCompletionStatus.Complete)
{
    /// <summary>v15 以前建立的 run 沒有法源摘要；保留 null 並在 UI 標為 legacy，不補算。</summary>
    public bool IsLegalSourceLegacy => LegalSourceDigest is null;
}

/// <summary>單一構成要件分析結果；<paramref name="Quotes"/> 為落庫當時的來源座標（首現、Ordinal）。</summary>
public sealed record AnalysisElementRecord(
    Guid ElementId,
    Guid RunId,
    string Offense,
    string Element,
    string Support,
    string Against,
    ElementStatus Status,
    ElementInference Inference,
    IReadOnlyList<SourceReference> Quotes,
    string ArticleKey,
    string LawVersionId,
    LegalVerificationStatus VerificationStatus,
    IReadOnlyList<FactId> FactIds);

/// <summary>單一證據缺口記錄。</summary>
public sealed record AnalysisGapRecord(Guid GapId, Guid RunId, GapCategory Category, string Text);

/// <summary>
/// 讀取視圖：一次分析 run 連同其元素與缺口；<paramref name="IsStale"/> 於讀取時以
/// 案件目前修訂大於 run 綁定的來源修訂計算，來源前進後舊 run 即為過期。
/// </summary>
public sealed record AnalysisRunView(
    AnalysisRunRecord Run,
    IReadOnlyList<AnalysisElementRecord> Elements,
    IReadOnlyList<AnalysisGapRecord> Gaps,
    bool IsStale);
