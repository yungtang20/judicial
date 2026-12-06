namespace Judicial3.Legal.Analysis;

/// <summary>Research-only elements for sexual autonomy and child sexual-exploitation review.</summary>
public static class SexualAutonomyCatalog
{
    private const string ForcedIntercourse = "C0000001:221";
    private const string Aggravated = "C0000001:222";
    private const string Opportunistic = "C0000001:225";
    private const string Underage = "C0000001:227";
    private const string Authority = "C0000001:228";
    private const string ChildDefinition = "D0050023:2";
    private const string PaidContact = "D0050023:31";
    private const string Procurement = "D0050023:32";
    private const string ForcedPaidContact = "D0050023:33";
    private const string Performance = "D0050023:35";
    private const string Production = "D0050023:36";
    private const string Distribution = "D0050023:38";
    private const string Possession = "D0050023:39";

    private static readonly LegalElementDefinition[] Elements =
    [
        new("SEXUAL_INTERCOURSE", "性交行為", "對男女為性交行為", ForcedIntercourse, [ForcedIntercourse],
            "僅查明法定行為與必要事實，不要求與爭點無關的私密細節。", "請說明發生時間、地點、雙方、行為類型與可核對資料，無須描述無關細節。"),
        new("SEXUAL_COERCION_METHOD", "違反意願強制方法", "以強暴、脅迫、恐嚇、催眠術或其他違反意願之方法", ForcedIntercourse, [ForcedIntercourse],
            "查明具體手段、意願表達及當時情境，不以事後關係變化倒推。", "請說明對方使用何種言行或方法，以及如何表達拒絕、無法表達或受到控制。"),
        new("SEXUAL_AGGRAVATION", "加重強制性交事由", "符合第222條所列加重情形", Aggravated, [Aggravated],
            "逐款核對加重事由，不能僅以情節嚴重概括。", "請指出可能涉及的法定加重款項及對應事實，不確定者保留待查。"),
        new("SEXUAL_CONTACT_TYPE", "性交或猥褻行為類型", "對男女為性交或猥褻行為", Opportunistic, [Opportunistic],
            "分別記錄性交或猥褻路徑，維持中性且避免不必要細節。", "請說明涉及哪一類行為、時間地點與可核對資料。"),
        new("SEXUAL_INCAPACITY", "難以抗拒狀態", "利用對方精神、身體障礙、心智缺陷或其他相類情形不能或不知抗拒", Opportunistic, [Opportunistic],
            "查明當時能力狀態、原因、行為人認識及與行為的利用關係。", "請說明當時意識、理解、行動或表達能力，以及對方如何知悉或利用。"),
        new("UNDERAGE_AGE", "未滿16歲年齡", "行為對象未滿16歲", Underage, [Underage],
            "查明出生日期與行為時年齡，區分未滿14歲與14歲以上未滿16歲之法定級距。", "請提供行為日期與雙方出生日期或年齡證明，不確定者標示待查。"),
        new("UNDERAGE_ACT_TYPE", "對未滿16歲者之性交或猥褻", "對未滿16歲之男女為性交或猥褻行為", Underage, [Underage],
            "分別記錄行為類型、對象年齡及行為人，避免以關係或外觀推定。", "請說明行為類型、發生時間與可核對資料，無須描述無關私密細節。"),
        new("AUTHORITY_RELATION", "法定權勢關係", "親屬、監護、教養、教育、訓練、救濟、醫療、公務、業務或其他相類監督扶助照顧關係", Authority, [Authority],
            "逐項查明法定關係與實際監督扶助內容，不從一般認識或職稱直接推定。", "請說明雙方關係、職責、接觸原因及一方如何受監督或照顧。"),
        new("AUTHORITY_EXPLOITATION", "利用權勢或機會", "利用權勢或機會為性交或猥褻行為", Authority, [Authority],
            "查明權勢或機會如何被利用，與強制方法及一般合意爭點分開。", "請說明該關係如何影響接觸、決定或行為機會，以及具體利用方式。"),
        new("AUTHORITY_CONTACT_TYPE", "權勢性交或猥褻類型", "對受監督扶助者為性交或猥褻行為", Authority, [Authority],
            "分別記錄性交或猥褻路徑及對象，維持中性問句。", "請說明行為類型、時間地點與可核對資料。"),
        new("CHILD_AGE", "兒童或少年對象", "對象屬兒童或少年", ChildDefinition, [ChildDefinition],
            "查明行為時年齡及適用法律定義；不同條文的年齡路徑另列。", "請提供行為日期與對象出生日期或年齡資料，不確定者標示待查。"),
        new("PAID_SEXUAL_CONTACT", "有對價性交或猥褻", "有對價之性交或猥褻行為", PaidContact, [PaidContact],
            "查明對價內容、約定、交付與性行為之連結，不僅以金錢往來推定。", "請說明約定或交付的金錢、物品或利益，以及與行為的關聯。"),
        new("CHILD_PAID_AGE_TIER", "兒少有對價行為年齡路徑", "區分未滿16歲與16歲以上未滿18歲", PaidContact, [PaidContact],
            "未滿16歲依刑法規定處罰；第31條第2項另查16歲以上未滿18歲及成年行為人。", "請提供行為日與雙方年齡資料，並指出適用哪一年齡路徑。"),
        new("CHILD_PAID_ADULT_ACTOR", "成年有對價行為人", "行為人為18歲以上之人", PaidContact, [PaidContact],
            "第31條第2項須另查行為人是否成年。", "請提供行為人出生日期或行為時年齡資料。"),
        new("CHILD_PROCUREMENT_ACT", "使兒少有對價性行為", "引誘、容留、招募、媒介、協助或以他法使兒少為有對價性交或猥褻", Procurement, [Procurement],
            "分別記錄引誘、容留、招募、媒介或協助，與實際有對價行為人分開。", "請說明誰以何種方式安排、介紹、提供場所或協助，以及對價約定。"),
        new("CHILD_COERCION_METHOD", "使兒少有對價性行為強制方法", "以強暴、脅迫、恐嚇、監控、藥劑、催眠術或其他違反意願方法", ForcedPaidContact, [ForcedPaidContact],
            "查明法定強制方法及違反意願，與一般招募媒介分開。", "請說明具體控制、威嚇、藥物或其他方法，以及對方如何受到支配。"),
        new("CHILD_SEXUAL_PERFORMANCE_ACT", "使兒少供人觀覽性行為", "引誘、容留、招募、媒介、協助或以他法使兒少為供人觀覽的性交或猥褻", Performance, [Performance],
            "查明安排行為、實際或預定觀覽與兒少對象，區分單純拍攝路徑。", "請說明誰安排、在何處、以何種方式供誰觀覽及相關通訊。"),
        new("CHILD_AUDIENCE", "供人觀覽", "兒少性交或猥褻行為以供人觀覽", Performance, [Performance],
            "查明現場、直播、錄影播放或其他觀覽方式與受眾。", "請說明觀覽者、平台、現場或傳播方式及可核對紀錄。"),
        new("CHILD_SEXUAL_IMAGE", "兒少性影像或法定物品", "兒童或少年的性影像、與性相關而客觀上足以引起性慾或羞恥之圖畫語音或其他物品", ChildDefinition, [ChildDefinition],
            "確認內容類型、涉及對象與載體，不要求在回答中展示或重製兒少性影像。", "請提供扣案編號、載體、來源與鑑識資料，勿在筆錄中附加或重製影像。"),
        new("CHILD_IMAGE_PRODUCTION_ACT", "拍攝製造重製兒少性影像", "拍攝、製造或重製兒少性影像或法定物品", Production, [Production],
            "分別查明拍攝、製造、重製及參與者，保留原始檔與鑑識資料。", "請說明誰在何時以何種設備或方式拍攝、製作或複製，以及檔案流向。"),
        new("CHILD_IMAGE_DISTRIBUTION_ACT", "散布交付或販賣兒少性影像", "散布、播送、交付、公然陳列、供人觀覽聽聞或販賣兒少性影像", Distribution, [Distribution],
            "逐項確認傳播或販賣行為、受眾、平台與檔案控制。", "請說明帳號、平台、傳播對象、時間、對價與可保存的紀錄，勿重製影像。"),
        new("CHILD_IMAGE_POSSESSION_ACT", "持有兒少性影像", "無正當理由持有兒少性影像", Possession, [Possession],
            "查明持有、支配、檔案位置與知情，區分支付對價持有與一般持有。", "請說明檔案所在設備或帳號、取得時間、管理方式與是否支付對價。"),
        new("CHILD_NO_JUSTIFICATION", "兒少性影像持有無正當理由", "持有兒少性影像無正當理由", Possession, [Possession],
            "保存法定職務、依法保存或其他正當理由與反證。", "請說明取得與持有原因、職務依據、通報或移交處置及證明。")
    ];

    public static IReadOnlyList<LegalElementDefinition> All => Elements;
}
