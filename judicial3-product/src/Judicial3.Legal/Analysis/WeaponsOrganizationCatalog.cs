namespace Judicial3.Legal.Analysis;

/// <summary>Research-only elements for firearms, ammunition, fish guns and criminal organizations.</summary>
public static class WeaponsOrganizationCatalog
{
    private const string Firearms = "D0080047:8";
    private const string FishGuns = "D0080047:9";
    private const string Ammunition = "D0080047:12";
    private const string OrganizationDefinition = "C0000013:2";
    private const string OrganizationLead = "C0000013:3";
    private const string OrganizationRecruit = "C0000013:4";
    private const string OrganizationFinance = "C0000013:6";

    private static readonly LegalElementDefinition[] Elements =
    [
        new("FIREARM_OBJECT", "法定槍砲物件", "第8條所列制式或非制式槍砲", Firearms, [Firearms],
            "查明槍枝種類、結構、功能與鑑驗資料，不以名稱或外觀直接推定。", "請提供扣案物、照片、序號、鑑驗與保管資料，勿自行操作或拆解。"),
        new("FIREARM_SUPPLY_ACT", "槍砲製造販賣運輸等行為", "製造、販賣、運輸、轉讓、出租或出借法定槍砲", Firearms, [Firearms],
            "分別記錄供應行為與持有行為，確認行為人與物件流轉。", "請說明誰在何時何地以何種方式交付、運送、出租或出借何物。"),
        new("FIREARM_POSSESSION", "槍砲持有寄藏或陳列", "持有、寄藏或意圖販賣而陳列法定槍砲", Firearms, [Firearms],
            "查明實際持有、保管、支配與陳列意圖，不從查獲地點直接推定。", "請說明物件由誰保管、放置何處、誰可接觸及陳列目的。"),
        new("FIREARM_NO_PERMISSION", "槍砲未經許可", "未經主管機關許可", Firearms, [Firearms],
            "查明許可、登記、資格與有效範圍，不預設查無許可。", "請提供許可證、登記資料或主管機關查復結果。"),
        new("FISH_GUN_OBJECT", "魚槍物件", "制式或非制式魚槍", FishGuns, [FishGuns],
            "查明是否為法定魚槍及鑑驗依據，與其他槍砲分開。", "請提供扣案物、照片、型式與鑑驗資料。"),
        new("FISH_GUN_ACT", "魚槍供應或持有行為", "未經許可製造、販賣、轉讓、出租、出借、持有、寄藏或意圖販賣而陳列魚槍", FishGuns, [FishGuns],
            "逐項確認實際行為，避免以單一罪名混記所有款項。", "請說明涉及哪一種製造、交付、持有或陳列行為及物件流向。"),
        new("FISH_GUN_NO_PERMISSION", "魚槍未經許可", "魚槍行為未經許可", FishGuns, [FishGuns],
            "查明許可及其適用範圍。", "請提供許可或主管機關查復資料。"),
        new("AMMUNITION_OBJECT", "法定子彈物件", "槍砲彈藥刀械管制條例所稱子彈", Ammunition, [Ammunition],
            "查明物件是否為子彈、數量、規格及鑑驗依據。", "請提供扣案清單、照片、數量、規格與鑑驗資料。"),
        new("AMMUNITION_SUPPLY_ACT", "子彈製造販賣運輸等行為", "製造、販賣、運輸、轉讓、出租或出借子彈", Ammunition, [Ammunition],
            "分別確認供應行為、參與者與物件流向。", "請說明誰製造、交付、運送、出租或出借，以及時間地點。"),
        new("AMMUNITION_POSSESSION", "子彈持有寄藏或陳列", "持有、寄藏或意圖販賣而陳列子彈", Ammunition, [Ammunition],
            "查明持有、支配、保管與陳列意圖，保留他人所有或知情爭點。", "請說明子彈由誰保管、放置何處、誰可接觸及陳列目的。"),
        new("AMMUNITION_NO_PERMISSION", "子彈未經許可", "子彈行為未經許可", Ammunition, [Ammunition],
            "查明許可、登記及有效範圍。", "請提供許可證、登記或主管機關查復資料。"),
        new("CRIMINAL_ORGANIZATION", "犯罪組織定義", "三人以上、具持續性或牟利性之有結構組織並符合法定手段或犯罪門檻", OrganizationDefinition, [OrganizationDefinition],
            "逐項查明人數、目的、手段、持續或牟利性及結構性；不以群聚或共同犯罪直接推定。", "請說明成員、關係、運作期間、分工、目的、活動與可核對資料。"),
        new("ORGANIZATION_LEAD_ACT", "發起主持操縱指揮", "發起、主持、操縱或指揮犯罪組織", OrganizationLead, [OrganizationLead],
            "區分領導與單純參與，保存實際決策或指揮事證。", "請說明誰建立、決策、指揮或控制哪些組織活動。"),
        new("ORGANIZATION_PARTICIPATION_ACT", "參與犯罪組織", "參與犯罪組織", OrganizationLead, [OrganizationLead],
            "查明知情參與及具體行為，並保留情節輕微與退出等資料。", "請說明何時如何加入、參與哪些活動、是否知情及目前狀態。"),
        new("ORGANIZATION_RECRUIT_ACT", "招募加入犯罪組織", "招募他人加入犯罪組織", OrganizationRecruit, [OrganizationRecruit],
            "查明招募對象、方法、內容及對象年齡，區分介紹接觸與招募加入。", "請說明向誰提出何種加入邀請、使用何種訊息或接觸方式。"),
        new("ORGANIZATION_COERCION_ACT", "強迫加入或妨害脫離", "以強暴、脅迫或其他非法方法使人加入或妨害成員脫離", OrganizationRecruit, [OrganizationRecruit],
            "另查強迫加入、妨害脫離及未遂，不與一般招募混同。", "請說明使用何種非法手段、對方如何受到加入或離開的限制。"),
        new("ORGANIZATION_FINANCING_ACT", "資助犯罪組織", "提供金錢或財產資助犯罪組織", OrganizationFinance, [OrganizationFinance],
            "查明資助標的、流向、知情與用途，不從金錢往來直接推定。", "請說明款項或財產數額、交付對象、用途、知情程度及交易紀錄。"),
        new("ORGANIZATION_NON_MEMBER", "非組織成員資助者", "資助者非犯罪組織成員", OrganizationFinance, [OrganizationFinance],
            "第6條資助罪須另查資助者是否非組織成員。", "請說明資助者是否曾加入、參與或退出組織及相關時間。")
    ];

    public static IReadOnlyList<LegalElementDefinition> All => Elements;
}
