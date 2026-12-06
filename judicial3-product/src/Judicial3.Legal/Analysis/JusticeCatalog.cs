namespace Judicial3.Legal.Analysis;

/// <summary>Research-only elements for offenses against official duties and the administration of justice.</summary>
public static class JusticeCatalog
{
    private const string Obstruction = "C0000001:135";
    private const string GroupObstruction = "C0000001:136";
    private const string OfficialProperty = "C0000001:138";
    private const string OfficialInsult = "C0000001:140";
    private const string Harboring = "C0000001:164";
    private const string Evidence = "C0000001:165";
    private const string Perjury = "C0000001:168";
    private const string Accusation = "C0000001:169";

    private static readonly LegalElementDefinition[] Elements =
    [
        new("OFFICIAL_DUTY", "公務員依法執行職務", "公務員當時依法執行職務", Obstruction, [Obstruction],
            "查明公務員身分、職務內容、時間與依法執行依據，不預設合法性爭議已解決。", "請說明在場人員、職務、執行時間地點、告知與相關文件。"),
        new("OFFICIAL_COERCION", "對公務員施強暴脅迫", "對依法執行職務公務員施強暴脅迫", Obstruction, [Obstruction],
            "查明具體強暴脅迫及對象，區分爭執、言語不滿與法定方法。", "請依時間說明誰對誰實施何種力量或威嚇，以及現場反應。"),
        new("PUBLIC_PLACE", "公共或公眾得出入場所", "在公共場所或公眾得出入場所", GroupObstruction, [GroupObstruction],
            "查明場所開放狀態與實際使用情況。", "請描述場所位置、開放範圍、出入人員與當時狀態。"),
        new("GROUP_THREE", "聚集三人以上", "聚集三人以上犯妨害公務", GroupObstruction, [GroupObstruction],
            "查明聚集人數、共同行為與時間，不僅以現場總人數推定。", "請說明聚集人數、各人身分、到場與行動經過。"),
        new("OFFICIAL_GROUP_ROLE", "群眾妨害公務角色", "首謀、下手實施強暴脅迫或在場助勢", GroupObstruction, [GroupObstruction],
            "分別查明首謀、下手實施與在場助勢，不將單純在場視為助勢。", "請說明每個人的具體言行、位置及對群眾行動的影響。"),
        new("OFFICIAL_PROPERTY", "公務員職務掌管物品", "公務員職務上掌管或委託第三人掌管之文書、圖畫、物品", OfficialProperty, [OfficialProperty],
            "查明物件種類、職務關聯、掌管人與保管狀態。", "請描述物件、用途、保管人、存放位置及職務關聯。"),
        new("OFFICIAL_PROPERTY_ACT", "毀棄損壞隱匿或致不堪用", "毀棄、損壞、隱匿公務物品或致令不堪用", OfficialProperty, [OfficialProperty],
            "分別記錄毀棄、損壞、隱匿與不堪用結果，保留修復及用途資料。", "請說明對物件做了什麼、何時發現及目前能否使用。"),
        new("OFFICIAL_INSULT", "當場侮辱公務員或職務", "公務員依法執行職務時當場侮辱或對其職務公然侮辱", OfficialInsult, [OfficialInsult],
            "區分第140條侮辱與第135條強暴脅迫，並查明公然或當場條件。", "請重述必要言詞或動作、時間地點、在場人及所指職務，避免推論性標籤。"),
        new("HARBOR_PERSON", "藏匿對象", "犯人或依法逮捕拘禁之脫逃人", Harboring, [Harboring],
            "查明對象身分及其犯人或依法逮捕拘禁脫逃人的狀態，不預設最終有罪。", "請說明對象身分、涉及案件、逮捕拘禁或脫逃狀態及所知資訊。"),
        new("HARBOR_ACT", "藏匿或使之隱避", "藏匿犯人或脫逃人或使之隱避", Harboring, [Harboring],
            "查明提供處所、協助移動、掩護或其他藏匿隱避行為及知情。", "請說明誰提供何種場所、交通、掩護或協助，以及何時知道對象狀態。"),
        new("HARBOR_SUBSTITUTE", "頂替行為", "意圖藏匿犯人或脫逃人而頂替", Harboring, [Harboring],
            "頂替為另一法定路徑，另查意圖與冒名內容。", "請說明是否冒稱身分、承認他人行為或提供不實資料及其目的。"),
        new("CRIMINAL_CASE_EVIDENCE", "他人刑事被告案件證據", "關係他人刑事被告案件之證據", Evidence, [Evidence],
            "查明證據與他人刑事被告案件的關聯，區分自己案件與民事資料。", "請說明證據名稱、內容、所涉案件、持有人及證明方向。"),
        new("EVIDENCE_TAMPERING_ACT", "偽變造湮滅隱匿證據", "偽造、變造、湮滅或隱匿他人刑事案件證據", Evidence, [Evidence],
            "逐項記錄證據處置與實際內容變化，不從遺失直接推定湮滅。", "請說明對證據實施何種製作、修改、毀棄或隱藏，以及原始狀態。"),
        new("EVIDENCE_USE_ACT", "使用偽變造證據", "使用偽造或變造之刑事案件證據", Evidence, [Evidence],
            "分別查明證據來源、偽變造知情與提出使用行為。", "請說明何時向誰提出何種證據，以及何時知道其真偽爭議。"),
        new("PROCEEDING_CONTEXT", "審判或檢察偵查程序", "於法院審判或檢察官偵查時陳述", Perjury, [Perjury],
            "查明程序、日期、主持人與陳述人身分，排除其他詢問情境。", "請說明陳述發生於哪一案件、哪次審判或偵查及陳述人身分。"),
        new("SWORN_STATEMENT", "供前或供後具結", "證人、鑑定人或通譯依法具結", Perjury, [Perjury],
            "查明具結方式、時間與具結文，不能僅以製作筆錄替代。", "請提供具結文、筆錄或錄音錄影中具結與權利告知部分。"),
        new("FALSE_STATEMENT", "虛偽陳述", "就案情重要事項為虛偽陳述", Perjury, [Perjury],
            "逐句對照陳述與客觀資料，區分記憶錯誤、意見與虛偽陳述爭點。", "請指出具體陳述、相反資料及陳述人可接觸的資訊來源。"),
        new("MATERIAL_FACT", "案情重要關係事項", "虛偽內容屬於案情有重要關係之事項", Perjury, [Perjury],
            "說明該事項與待證事實的關聯，不將任何不實細節等同重要事項。", "請說明該陳述會影響哪一項案件事實或判斷。"),
        new("FALSE_ACCUSATION_INTENT", "使人受刑事或懲戒處分意圖", "意圖他人受刑事或懲戒處分", Accusation, [Accusation],
            "由申告內容、對象與客觀事證檢驗意圖，不從未成立案件倒推誣告。", "請說明提出內容、希望受理機關如何處理及所依據的資料來源。"),
        new("ACCUSATION_TO_AUTHORITY", "向該管公務員申告", "向該管公務員誣告他人", Accusation, [Accusation],
            "查明受理者、申告具體內容及真偽依據，保留錯誤陳述與故意誣告差異。", "請提供告訴、告發或檢舉內容、受理機關、時間及被指控事實。"),
        new("FALSE_ACCUSATION_EVIDENCE", "誣告證據方法", "意圖使人受處分而偽變造證據或使用偽變造證據", Accusation, [Accusation],
            "此為誣告另一行為路徑，另查證據製作、修改、使用與目的。", "請說明涉及何種證據、如何製作或修改、向誰提出及目的。")
    ];

    public static IReadOnlyList<LegalElementDefinition> All => Elements;
}
