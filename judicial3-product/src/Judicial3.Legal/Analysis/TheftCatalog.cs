namespace Judicial3.Legal.Analysis;

/// <summary>
/// Research-only elements for theft and misappropriation of lost property.
/// The possession distinction is an issue to investigate, not a presumption of guilt.
/// Statute anchors were checked against the official 2026-12-03 feed; event-date applicability
/// and legal review remain unverified.
/// </summary>
public static class TheftCatalog
{
    public const string TheftStatute = "C0000001:320";
    public const string LostPropertyStatute = "C0000001:337";

    private static readonly LegalElementDefinition[] Elements =
    [
        new("THEFT_OBJECT", "他人動產", "被取走之物屬他人動產", TheftStatute,
            [TheftStatute], "確認物品、所有人或持有人及性質，不與無主物或本人之物混同。",
            "請說明被取走的動產、所有人或持有人及價值。"),
        new("THEFT_TAKING", "竊取行為", "有竊取他人動產之行為", TheftStatute,
            [TheftStatute], "查物品如何被取走、控制如何移轉及當時是否仍有占有。",
            "請說明涉及的物品、如何移動、時間地點與當時控制狀態。"),
        new("THEFT_INTENT", "不法所有意圖", "意圖為自己或第三人不法所有", TheftStatute,
            [TheftStatute], "查取物時意圖、約定及後續處置；不因事後返還或未返還直接推定意圖。",
            "請說明當時移動或持有物品的目的、事前約定，以及事後處置或返還經過。"),
        new("THEFT_ATTEMPT", "已著手而未遂", "竊取結果未發生時，獨立審查是否已著手實行竊取行為", TheftStatute,
            [TheftStatute, "C0000001:25"], "區分單純預備與已著手實行；不得將僅有意圖或尋找機會直接等同竊盜未遂。",
            "請說明已進行的具體行為、停止原因，以及是否發生持有移轉。"),

        new("EMBEZZLEMENT_LOST_OBJECT", "遺失物等離本人所持有之物", "侵占之客體為遺失物、漂流物或其他離本人所持有之物", LostPropertyStatute,
            [LostPropertyStatute], "查物品在行為時是否已離本人持有；仍受本人或他人占有支配之物不得直接當成第337條客體。",
            "請說明物品在行為前後由誰持有、置於何處，以及何時脫離原持有人的控制。"),
        new("EMBEZZLEMENT_LOST_INTENT", "不法所有意圖", "意圖為自己或第三人不法之所有", LostPropertyStatute,
            [LostPropertyStatute], "區分暫時保管、尋找所有人或送交權責機關與占為己有的意圖。",
            "請說明取得物品時的目的，以及之後尋找所有人、保管、送交或處分物品的經過。"),
        new("EMBEZZLEMENT_LOST_TAKING", "侵占行為", "侵占遺失物、漂流物或其他離本人所持有之物", LostPropertyStatute,
            [LostPropertyStatute], "查是否將物品納入自己或第三人支配並排斥原權利人，不以單純拾得直接推定侵占。",
            "請說明取得物品後如何保管或處分，以及是否曾拒絕返還、隱匿或移轉。"),
        new("POSSESSION_AT_ACT_TIME", "行為時持有狀態", "以行為時物品是否仍在他人持有支配下，區分竊盜與侵占遺失物的候選方向", LostPropertyStatute,
            [LostPropertyStatute, TheftStatute], "這是罪名分流爭點，不是獨立犯罪要件；不得先假定物品已遺失或仍被持有。",
            "請依時間序說明物品最後由誰持有、如何脫離控制，以及行為人取得時的現場狀態。")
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
