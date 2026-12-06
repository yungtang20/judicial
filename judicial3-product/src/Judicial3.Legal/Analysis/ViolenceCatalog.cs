namespace Judicial3.Legal.Analysis;

/// <summary>Statutory elements for synthetic homicide, abandonment, abortion and domestic-violence review.</summary>
public static class ViolenceCatalog
{
    private const string Homicide = "C0000001:271";
    private const string Ascendant = "C0000001:272";
    private const string Abandonment = "C0000001:293";
    private const string DutyAbandonment = "C0000001:294";
    private const string AssistedAbortion = "C0000001:289";
    private const string ProfitAbortion = "C0000001:290";
    private const string ForcedAbortion = "C0000001:291";
    private const string AbortionPublicity = "C0000001:292";
    private const string DomesticDefinition = "D0050071:2";
    private const string DomesticRelation = "D0050071:3";
    private const string DomesticOrder = "D0050071:14";
    private const string DomesticViolation = "D0050071:61";
    private const string DomesticNotification = "D0050071:50";

    private static readonly LegalElementDefinition[] Elements =
    [
        new("HOMICIDE_ACT", "殺人行為", "實施殺人之作為或不作為", Homicide, [Homicide],
            "查明行為人實施何種足以致死的作為或不作為。",
            "請依時間說明誰對誰實施何種行為，以及可核對的現場或醫療資料。"),
        new("HOMICIDE_RESULT", "死亡結果與因果", "發生死亡結果且與行為有因果關係", Homicide, [Homicide],
            "查明被害人是否死亡及死亡與行為之因果關係，不預設死因。",
            "請說明死亡時間、地點、發現經過及醫療或相驗資料。"),
        new("HOMICIDE_ATTEMPT", "殺人未遂", "已著手殺人而未發生死亡結果", Homicide, [Homicide],
            "已著手而未發生死亡結果時，另查未遂處罰依據。",
            "請說明已實施到何種程度、未發生死亡結果的原因及後續處置。"),
        new("HOMICIDE_ASCENDANT", "直系血親尊親屬關係", "被害人為行為人之直系血親尊親屬", Ascendant, [Ascendant],
            "查明被害人是否為行為人之直系血親尊親屬。",
            "請說明雙方親屬關係及可核對的身分或戶籍資料。"),
        new("ABANDONED_PERSON_HELPLESS", "無自救力之人", "對象無自救力", Abandonment, [Abandonment],
            "查明對象是否因年齡、疾病、傷勢或其他原因無自救力。",
            "請說明對象當時的年齡、身心狀態、行動能力及可取得協助的情況。"),
        new("ABANDONMENT_ACT", "遺棄行為", "遺棄無自救力之人", Abandonment, [Abandonment],
            "查明是否遺棄無自救力之人，勿僅以離開現場直接推定。",
            "請說明誰在何時何地留下對象、離開前後安排及現場環境。"),
        new("DUTY_TO_SUPPORT", "依法令或契約扶助義務", "對無自救力者負有依法令或契約之扶助義務", DutyAbandonment, [DutyAbandonment],
            "查明行為人是否負有依法令或契約之扶助、養育或保護義務。",
            "請說明雙方關係、照護安排、契約或其他義務來源。"),
        new("DUTY_ABANDONMENT_ACT", "違反義務之遺棄或不扶助", "遺棄或不為生存所必要之扶助", DutyAbandonment, [DutyAbandonment],
            "查明是否遺棄或不為其生存所必要之扶助、養育或保護。",
            "請說明應提供而未提供的扶助、持續時間及對象實際狀況。"),
        new("DUTY_ABANDONMENT_ATTEMPT", "義務遺棄未遂", "義務遺棄未既遂", DutyAbandonment, [DutyAbandonment],
            "義務遺棄未既遂時另查未遂處罰，不自行推定著手。",
            "請說明行為進行到何階段及未完成的原因。"),
        new("ABORTION_CONSENT", "受胎婦女囑託或承諾", "受懷胎婦女囑託或得其承諾", AssistedAbortion, [AssistedAbortion],
            "查明受胎婦女是否囑託或承諾，區分第289條與第291條路徑。",
            "請說明是否提出請求或同意、表達方式、時間及對象。"),
        new("ABORTION_ACT", "使婦女墮胎行為", "以藥物或其他方法使婦女墮胎", AssistedAbortion, [AssistedAbortion],
            "查明是否以藥物、手術或其他方法使婦女墮胎及實際結果。",
            "請說明實施者、方法、時間地點及醫療紀錄，不要求不必要的私密細節。"),
        new("ABORTION_PROFIT", "墮胎營利意圖", "意圖營利而實施墮胎", ProfitAbortion, [ProfitAbortion],
            "查明是否意圖營利而實施墮胎，與一般受囑託墮胎分開。",
            "請說明費用、報酬、招攬或其他與營利有關的客觀事實。"),
        new("ABORTION_NO_CONSENT", "未受囑託或未得承諾", "未受懷胎婦女囑託或未得承諾", ForcedAbortion, [ForcedAbortion],
            "查明是否未受囑託或未得承諾而使婦女墮胎，保留反證。",
            "請說明是否曾表達拒絕、未同意或撤回同意，以及行為人如何知悉。"),
        new("ABORTION_PUBLICITY", "墮胎方法公開介紹", "公開介紹墮胎方法或物品或表示其地點", AbortionPublicity, [AbortionPublicity],
            "查明是否以文字、圖畫或他法公開介紹墮胎方法或物品，或公開表示其地點。",
            "請提供發布內容、渠道、受眾、時間及是否公開可得。"),
        new("DOMESTIC_ABUSE", "家庭暴力行為", "家庭成員間實施身體、精神或經濟上不法侵害", DomesticDefinition, [DomesticDefinition],
            "查明家庭成員間是否有身體、精神或經濟上騷擾、控制、脅迫或其他不法侵害。",
            "請說明具體言行、頻率、時間、控制或侵害內容及可核對資料。"),
        new("DOMESTIC_RELATION", "家庭成員關係", "雙方具有法定家庭成員關係", DomesticRelation, [DomesticRelation],
            "查明雙方是否符合配偶、同居、親屬或其他法定家庭成員關係。",
            "請說明雙方現在或過去的婚姻、同居或親屬關係及未成年子女情形。"),
        new("DOMESTIC_ORDER_VALID", "有效保護令及款項", "法院核發且有效的保護令與具體款項", DomesticOrder, [DomesticOrder],
            "查明保護令核發機關、有效期間、送達與具體禁止或命令款項。",
            "請提供保護令、送達與效力資料，並指出涉及哪一款項。"),
        new("DOMESTIC_ORDER_KNOWN", "知悉保護令內容", "相對人知悉保護令及具體內容", DomesticViolation, [DomesticViolation],
            "查明相對人是否知悉有效保護令及其具體內容。",
            "請說明何時以何種方式收到或知悉保護令，以及理解哪些款項。"),
        new("DOMESTIC_ORDER_VIOLATION", "違反保護令款項", "違反第61條所列保護令裁定", DomesticViolation, [DomesticViolation],
            "逐款比對行為是否違反第61條所列保護令裁定，不擴張至未列款項。",
            "請依時間說明具體行為並對照保護令款項，提供聯絡、位置或處遇紀錄。"),
        new("DOMESTIC_SUSPICION", "疑似家庭暴力情事", "執行職務時知有疑似家庭暴力", DomesticNotification, [DomesticNotification],
            "查明執行職務時知悉的疑似家庭暴力事實，不預設犯罪成立。",
            "請說明何時執行何種職務、觀察或接獲哪些疑似家暴資訊。"),
        new("DOMESTIC_NOTIFICATION_DUTY", "家暴通報義務與期限", "法定通報人至遲24小時內通報", DomesticNotification, [DomesticNotification],
            "查明通報人身分、通報對象及是否至遲24小時內通報；這是程序檢查，不是罪名。",
            "請說明通報人職務、知悉時間、通報時間、受理機關及通報紀錄。")
    ];

    public static IReadOnlyList<LegalElementDefinition> All => Elements;
}
