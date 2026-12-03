namespace Judicial3.Legal.Analysis;

/// <summary>
/// Research-only element catalog for the fraud/debt slice. A statute anchor is a review
/// reference, not a finding that the element is satisfied or that the law applied on any date.
/// </summary>
public sealed record LegalElementDefinition(
    string Id,
    string Name,
    string Description,
    string Statute,
    IReadOnlyList<string> SourceIds,
    string Requirement,
    string QuestionHint);

public static class FraudDebtCatalog
{
    public const string FraudStatute = "C0000001:339";
    public const string CivilDelay = "B0000001:229";
    public const string CivilNoFault = "B0000001:230";
    public const string CivilDelayDamage = "B0000001:231";
    public const string FraudJudgment = "TPSM,115,台上,3231,20260924,1";

    private static readonly LegalElementDefinition[] Elements =
    [
        new("FRAUD_KNOWLEDGE", "詐欺故意", "就詐術及構成犯罪的事實具備故意", "C0000001:13",
            ["C0000001:13"], "區分當時的認識與意思、事後變故；不得用後來未付款反推當時故意。",
            "請說明行為當時對相關事實的認識，以及作成決定的經過；事後發生的變化請分開陳述。"),
        new("FRAUD_INTENT", "不法所有意圖", "意圖為自己或第三人不法之所有", FraudStatute,
            [FraudStatute], "是否意圖為自己或第三人不法所有該物，須依行為時事證審查。",
            "請說明當時對財物歸屬及返還安排的理解與約定內容。"),
        new("FRAUD_DECEPTION", "詐術行為", "以詐術使人陷於錯誤", FraudStatute,
            [FraudStatute], "確認行為人說了什麼或做了什麼、何處不實；如主張不作為，另查告知義務及其依據。",
            "請說明對方當時具體說了或做了什麼，以及哪些內容與後來查知的事實不一致。"),
        new("FRAUD_ERROR", "被害人錯誤", "被害人基於詐術陷於錯誤", FraudStatute,
            [FraudStatute, FraudJudgment], "辨明相對人當時的認知；明知真相而同意處分，不因未獲付款就等於陷於錯誤。",
            "請說明當時對對方所述內容的理解，以及是基於哪些資訊形成該理解。"),
        new("FRAUD_DISPOSITION", "處分財產", "交付本人或第三人之物", FraudStatute,
            [FraudStatute], "確認實際交付的物、交付人及受領人；僅作承諾或提供勞務不是物之交付。",
            "請說明實際交付的物品、時間、交付人與受領人；若未交付物品，請說明當時的安排。"),
        new("FRAUD_DAMAGE", "財產損害", "致受財產上損害", FraudStatute,
            [FraudStatute, FraudJudgment], "確認受損主體、具體財產損害與依據，不以契約未履行直接替代。",
            "請說明目前具體的財產減少或損失項目、金額與計算依據。"),
        new("FRAUD_BENEFIT_INTENT", "取得不法利益之意圖", "意圖使自己或第三人不法取得財產上利益", FraudStatute,
            [FraudStatute], "辨明行為時預期的財產上利益、受益者與不法性的正反事證。",
            "請說明當時預期由何人取得何種財產上利益，以及相關約定。"),
        new("FRAUD_BENEFIT_DISPOSITION", "財產上利益的處分", "相對人基於錯誤而為造成財產變動的行為", FraudStatute,
            [FraudStatute], "區分提供勞務、免除給付等利益與物之交付，具體說明處分與結果。",
            "請說明當時是否存在提供勞務、免除給付或其他造成財產變動的安排。"),
        new("FRAUD_CAUSATION", "詐術至財產結果的因果鏈", "詐術造成錯誤，錯誤導致處分，處分造成財產結果", FraudStatute,
            [FraudStatute, FraudJudgment], "逐段釐清因果，包括沒有該說法時是否仍會作同一處分。",
            "請依序說明從接觸、陳述、決定到財產變動的經過；若未聽到該陳述，當時是否仍會作相同決定。"),
        new("FRAUD_BENEFIT_GAIN", "財產上不法利益", "是否以詐術取得財產上不法利益或使第三人取得", FraudStatute,
            [FraudStatute], "是否取得可辨識的財產上利益、其不法性與詐術之間關係，均待查證。",
            "請說明實際取得的財產上利益內容、取得人及目前狀態。"),
        new("FRAUD_ATTEMPT", "已著手而未遂", "既遂結果未發生時，獨立審查是否已著手實行該罪", "C0000001:25",
            ["C0000001:25", FraudStatute], "區分未著手與著手後未取得結果；不得將未交易或未付款直接等同詐欺未遂。",
            "請說明已進行的具體行為、停止原因，以及最後是否發生財產交付或利益移轉。"),
        new("CIVIL_OBLIGATION", "債務存在", "存在有效的給付義務", CivilDelay,
            [CivilDelay], "雙方間有成立有效之契約或法律關係，產生給付義務。",
            "請說明雙方約定的內容、成立方式與所產生的給付義務。"),
        new("CIVIL_DUE_DATE", "給付期限屆滿", "給付期限已屆滿或債權人得請求給付", CivilDelay,
            [CivilDelay], "確定期限屆滿；未定期限則查可請求時點、催告到達、所定期限屆滿或法律規定的同效事由。",
            "若沒有約定確定期限，請問是否有催告、訴狀、支付命令或送達等資料？請說明各文件的時間與到達情形。"),
        new("CIVIL_NON_PERFORMANCE", "未履行給付", "債務人未為給付", CivilDelay,
            [CivilDelay], "依適用的期限或催告路徑確認遲延起點，查該時點是否仍未為給付。",
            "請說明約定或催告所定期限屆滿時，給付是否已完成；若已部分給付，請說明範圍。"),
        new("CIVIL_NO_ATTRIUTABLE_CAUSE", "不可歸責事由", "是否有不可歸責於債務人之事由", CivilNoFault,
            [CivilNoFault], "若因不可歸責於債務人之事由致未為給付，不負遲延責任。",
            "請說明未能給付的原因、發生時間，以及當時有無可預見或可避免的情形。"),
        new("CIVIL_DELAY_DAMAGE", "因遲延而生之損害", "遲延損害賠償與遲延責任分開檢查", CivilDelayDamage,
            [CivilDelayDamage], "如主張損害賠償，確認損害及因果；遲延中的不可抗力另查第231條第2項但書。",
            "請說明因遲延具體增加的損害項目、金額與因果關係。")
    ];

    private static readonly IReadOnlyDictionary<string, LegalElementDefinition> Index =
        Elements.ToDictionary(element => element.Id, StringComparer.Ordinal);

    public static IReadOnlyList<LegalElementDefinition> All => Elements;

    public static bool TryFind(string id, out LegalElementDefinition element) =>
        Index.TryGetValue(id, out element!);

    public static LegalElementDefinition Find(string id) =>
        Index.TryGetValue(id, out LegalElementDefinition? element)
            ? element
            : throw new LegalAnalysisException("UNKNOWN_ELEMENT_ID");
}
