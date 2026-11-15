namespace Judicial3.Domain;

/// <summary>元素級構成要件的涵攝狀態；<see cref="Unknown"/> 表示輸入未載明，不得與「確定不成立」混同。</summary>
public enum ElementStatus { Satisfied, NotSatisfied, Unknown, Disputed }

/// <summary>元素判斷的推論標記：直接引自輸入（須帶逐字引文）／AI 由輸入推得／輸入欠缺。</summary>
public enum ElementInference { ConfirmedFact, AiInference, SourceMissing }

/// <summary>證據缺口三分類：主觀證據、客觀跡證、程序查核。</summary>
public enum GapCategory { SubjectiveEvidence, ObjectiveTrace, ProcedureCheck }

/// <summary>
/// 待落庫的單一構成要件分析輸入。<paramref name="Quotes"/> 是**已由呼叫命令層定位完成**的引文座標
/// （Desktop 以 <c>QuoteLocator</c> 對來源原文定位；任一引文未定位即整批拒收），
/// 儲存層不重做定位，只把座標落庫並在交易內驗證來源存在。
/// </summary>
public sealed record AnalysisElementInput(
    string Offense,
    string Element,
    string Support,
    string Against,
    ElementStatus Status,
    ElementInference Inference,
    IReadOnlyList<SourceReference> Quotes);

/// <summary>待落庫的證據缺口輸入：查什麼、怎麼查。</summary>
public sealed record AnalysisGapInput(GapCategory Category, string Text);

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
    DateTimeOffset CreatedAt);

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
    IReadOnlyList<SourceReference> Quotes);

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
