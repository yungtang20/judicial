namespace Judicial3.Domain;

/// <summary>
/// 問句建立來源（schema v11 的 question.origin）。<see cref="Legacy"/> 只代表「升級前既有問句」，
/// 不得用來推測該問句是人工或 AI 產生，也不得回填成其他值以外的猜測結果。
/// </summary>
public enum QuestionOrigin { Legacy, Manual, Ai, OfflineResearch }

/// <summary>
/// 正式詢問的開放式第一題文字（票 Core 03）。文字不預設任何犯罪罪名，
/// 只請受詢人就所見所聞完整陳述；承辦人可在建立時提供自己的問法取代本範本。
/// </summary>
public static class OpeningQuestionTemplate
{
    public const string DefaultText =
        "請你就本案發生的經過，從頭到尾按時間順序完整說明一次；包含當時的時間、地點、你在做什麼、看到與聽到什麼，以及是否有人在場；如有，請說明。";

    public const string DefaultPurpose =
        "程序第一題：請受詢人完整陳述（開放式問法，不預設罪名或特定構成要件）";
}

/// <summary>
/// 問句實際提出狀態。升級前既有問句沒有提出紀錄，狀態是「未知」而非「尚未提出」；
/// 系統不得把未知當事實，也不得回填推測值。
/// </summary>
public enum QuestionAskedState
{
    /// <summary>升級前既有問句（建立時間未記錄）：資料庫沒有提出紀錄，狀態未知。</summary>
    Unknown,
    /// <summary>v13 之後建立、尚未標記為已實際提出。</summary>
    NotAsked,
    /// <summary>已由承辦人明確標記提出的時間。</summary>
    Asked,
}

/// <summary>
/// 問句在該受詢人詢問順序中的角色。升級前既有問句的 <c>is_opening</c> 一律是 0（相容預設），
/// 不代表「不是第一題」，只是沒有紀錄，因此必須與新問句區分。
/// </summary>
public enum QuestionOpeningState
{
    /// <summary>升級前既有問句：順序角色未知（不得斷言其為或不是開放式第一題）。</summary>
    Unknown,
    /// <summary>v13 之後由承辦人建立的開放式第一題。</summary>
    Opening,
    /// <summary>v13 之後建立的其他問句。</summary>
    NotOpening,
}

/// <summary>
/// 問句的可追溯檢視（票 Core 03）：原文、建立來源類型（origin）、來源引文、建立時間、
/// 實際提出時間與是否為開放式第一題；origin 不識別具體建立人。
/// <see cref="AskedAt"/> 為 <c>null</c> 且有 <see cref="CreatedAt"/> 時代表「尚未實際提出」；
/// 兩者皆為 <c>null</c> 代表升級前既有問句，提出狀態未知（不猜測）。
/// </summary>
public sealed record QuestionTraceRecord(
    QuestionId Id,
    CaseId CaseId,
    ParticipantId Target,
    string Text,
    string Purpose,
    DraftState Review,
    QuestionOrigin Origin,
    bool IsOpening,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? AskedAt,
    IReadOnlyList<SourceReference> Sources)
{
    /// <summary>是否已由承辦人標記實際提出。未知不等於未提出。</summary>
    public bool IsAsked => AskedAt is not null;

    /// <summary>
    /// 提出狀態三態。升級前既有問句（無建立時間）回 <see cref="QuestionAskedState.Unknown"/>，
    /// 不可當成「尚未提出」；新問句未標記則為 <see cref="QuestionAskedState.NotAsked"/>。
    /// </summary>
    public QuestionAskedState AskedState => AskedAt is not null
        ? QuestionAskedState.Asked
        : CreatedAt is null ? QuestionAskedState.Unknown : QuestionAskedState.NotAsked;

    /// <summary>
    /// 順序角色三態。升級前既有問句（無建立時間）回 <see cref="QuestionOpeningState.Unknown"/>：
    /// <see cref="IsOpening"/> 的 0 只是相容預設，不可解讀為「不是第一題」。
    /// </summary>
    public QuestionOpeningState OpeningState => CreatedAt is null
        ? QuestionOpeningState.Unknown
        : IsOpening ? QuestionOpeningState.Opening : QuestionOpeningState.NotOpening;
}
