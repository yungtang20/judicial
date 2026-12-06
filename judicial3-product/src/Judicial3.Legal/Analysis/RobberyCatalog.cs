namespace Judicial3.Legal.Analysis;

/// <summary>Research-only elements for robbery, snatching and constructive robbery.</summary>
public static class RobberyCatalog
{
    private const string Robbery = "C0000001:328";
    private const string Snatching = "C0000001:325";
    private const string Constructive = "C0000001:329";

    private static readonly LegalElementDefinition[] Elements =
    [
        new("ROBBERY_METHOD", "強盜方法", "以強暴、脅迫、藥劑、催眠術或他法使人不能抗拒", Robbery, [Robbery],
            "查明具體手段及是否達使人不能抗拒，不僅憑暴力標籤推定。", "請說明使用的力量、言語、藥物或其他方法，以及對方實際反應。"),
        new("ROBBERY_RESISTANCE", "不能抗拒狀態", "被害人因強盜方法而至不能抗拒", Robbery, [Robbery],
            "區分不能抗拒與僅心生畏懼或來不及抗拒，保存反證。", "請說明當時能否反抗、逃離或求助，以及原因。"),
        new("ROBBERY_PROPERTY", "強取財物或財產上利益", "強取他人財物或財產上不法利益", Robbery, [Robbery],
            "查明標的、持有與移轉情形，不與恐嚇取財或搶奪混用。", "請說明何物或利益由誰持有、如何被取得及後續流向。"),
        new("ROBBERY_INTENT", "強盜不法所有意圖", "意圖為自己或第三人不法所有", Robbery, [Robbery],
            "由客觀事證檢驗不法所有意圖，不從取得結果倒推。", "請說明取得前後的表示、用途、返還或其他權源主張。"),
        new("ROBBERY_ATTEMPT", "強盜未遂", "強盜著手而未既遂", Robbery, [Robbery],
            "另查著手與未既遂原因，不將未遂併入既遂要件。", "請說明行為進行到何階段及未取得財物的原因。"),
        new("SNATCHING_OBJECT", "搶奪標的", "他人之動產", Snatching, [Snatching],
            "查明是否為他人動產及其持有狀態。", "請描述物品、持有人、位置及權屬資料。"),
        new("SNATCHING_ACT", "搶奪行為", "乘人不備或不及抗拒而掠取", Snatching, [Snatching],
            "查明是否乘人不備或不及抗拒掠取，與強盜的不能抗拒分開。", "請依時間說明如何接近、掠取及離開，以及被害人是否來得及反應。"),
        new("SNATCHING_INTENT", "搶奪不法所有意圖", "意圖為自己或第三人不法所有", Snatching, [Snatching],
            "由用途、處分與權源主張檢驗意圖。", "請說明掠取前後表示、物品用途與是否返還。"),
        new("SNATCHING_ATTEMPT", "搶奪未遂", "搶奪著手而未既遂", Snatching, [Snatching],
            "另查未遂，不因有接觸或拉扯即認既遂。", "請說明是否實際取得或控制物品及未完成原因。"),
        new("PRECEDING_THEFT_OR_SNATCHING", "前行竊盜或搶奪", "先實施竊盜或搶奪", Constructive, [Constructive],
            "查明前行為是竊盜或搶奪，與後續強暴脅迫分開記錄。", "請先說明最初取得或企圖取得物品的經過。"),
        new("IMMEDIATE_COERCION", "當場強暴脅迫", "於前行為後當場施以強暴脅迫", Constructive, [Constructive],
            "查明時間場所接續及強暴脅迫內容，不泛化為事後衝突。", "請說明衝突與前行為的時間地點接續、具體言行及對象。"),
        new("COERCION_PURPOSE", "防護贓物等目的", "為防護贓物、脫免逮捕或湮滅罪證", Constructive, [Constructive],
            "逐項檢驗三種法定目的，不從任何暴力行為直接推定。", "請說明施力或威嚇時說了什麼、正在保護何物或逃避何種處置。")
    ];

    public static IReadOnlyList<LegalElementDefinition> All => Elements;
}
