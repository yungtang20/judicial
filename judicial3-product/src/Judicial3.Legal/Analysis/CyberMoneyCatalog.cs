namespace Judicial3.Legal.Analysis;

/// <summary>Research-only elements for computer offenses and money laundering.</summary>
public static class CyberMoneyCatalog
{
    private const string Intrusion = "C0000001:358";
    private const string DataTampering = "C0000001:359";
    private const string Interference = "C0000001:360";
    private const string PublicComputer = "C0000001:361";
    private const string Malware = "C0000001:362";
    private const string Complaint = "C0000001:363";
    private const string LaunderingAct = "G0380131:2";
    private const string SpecificCrime = "G0380131:3";
    private const string LaunderingPenalty = "G0380131:19";

    private static readonly LegalElementDefinition[] Elements =
    [
        new("COMPUTER_SYSTEM", "他人電腦或相關設備", "他人之電腦或其相關設備", Intrusion, [Intrusion],
            "查明系統、設備、帳號與使用權限歸屬，不從設備所有權單獨推定存取權限。", "請說明系統或設備名稱、管理人、帳號與授權範圍。"),
        new("COMPUTER_INTRUSION_METHOD", "入侵方法", "無故輸入他人帳號密碼、破解保護措施或利用系統漏洞入侵", Intrusion, [Intrusion],
            "逐項查明帳密、破解或漏洞方法及實際入侵，不將單純登入等同犯罪。", "請說明如何取得或輸入憑證、繞過何種保護或使用何種漏洞。"),
        new("COMPUTER_NO_CAUSE", "電腦行為無正當理由", "無故入侵、取得、刪除、變更或干擾", Intrusion, [Intrusion],
            "查明授權、職務、測試或其他正當理由與範圍。", "請說明是否獲授權、授權人、範圍、期限及實際操作是否超出。"),
        new("EM_RECORD", "他人電磁紀錄", "他人電腦或相關設備之電磁紀錄", DataTampering, [DataTampering],
            "確認資料內容、所在系統、管理與備份情形。", "請說明資料類型、儲存位置、管理人、原始版本及備份。"),
        new("EM_TAMPERING_ACT", "取得刪除變更電磁紀錄", "取得、刪除或變更他人電磁紀錄", DataTampering, [DataTampering],
            "分別記錄取得、刪除與變更，保存原始紀錄及操作軌跡。", "請說明何時執行何種操作、使用何帳號或工具及資料前後差異。"),
        new("EM_DAMAGE", "公眾或他人損害", "致生損害於公眾或他人", DataTampering, [DataTampering],
            "查明具體損害、影響對象與因果，不僅以系統異常名稱推定。", "請說明服務、資料或業務受到何種影響、持續時間及修復成本。"),
        new("COMPUTER_INTERFERENCE_ACT", "干擾電腦行為", "以電腦程式或其他電磁方式干擾他人電腦或相關設備", Interference, [Interference],
            "查明干擾方式、指令、流量或程式與實際系統反應。", "請說明使用何種程式或電磁方式、操作時間及觀察到的干擾。"),
        new("PUBLIC_COMPUTER_SYSTEM", "公務機關電腦系統", "公務機關之電腦或相關設備", PublicComputer, [PublicComputer],
            "查明系統所屬或管理機關及用途，與一般他人系統分開。", "請提供系統所屬機關、管理單位、服務用途與識別資料。"),
        new("COMPUTER_BASE_OFFENSE", "前三條基礎犯罪", "對公務機關系統犯第358至360條之罪", PublicComputer, [PublicComputer],
            "第361條為加重規定，先分別核對基礎犯罪要件，不獨立推定犯罪。", "請指出涉及入侵、電磁紀錄或干擾的基礎行為及對應事證。"),
        new("MALWARE_PROGRAM", "專供犯罪電腦程式", "製作專供犯電腦犯罪本章之罪的程式", Malware, [Malware],
            "查明程式功能、設計用途及專供性，不將一般工具直接等同惡意程式。", "請提供程式功能、程式碼或樣本識別、設計文件與實際用途資料。"),
        new("MALWARE_USE", "供自己或他人犯罪使用", "提供程式供自己或他人犯本章之罪", Malware, [Malware],
            "查明製作、提供、取得與預定用途之連結，區分單純持有。", "請說明誰製作、提供或取得程式，以及用於哪一項電腦行為。"),
        new("CYBER_COMPLAINT_REQUIRED", "電腦犯罪告訴程序", "第358至360條之罪須告訴乃論", Complaint, [Complaint],
            "另查合法告訴權人、告訴期間與撤回；此為程序檢查，不是犯罪構成要件。", "請提供告訴人、告訴對象、提出日期、受理機關及是否撤回。"),
        new("SPECIFIC_CRIME_PROCEEDS", "特定犯罪所得", "財物或財產上利益屬於第3條特定犯罪所得", SpecificCrime, [SpecificCrime],
            "查明前置犯罪是否落入第3條及所得與該犯罪的連結，不僅以可疑金流推定。", "請說明前置犯罪、款項或利益來源、金流與可核對的案件資料。"),
        new("MONEY_LAUNDERING_ACT", "洗錢行為", "隱匿掩飾來源、妨礙調查保全、收受持有使用他人所得或交易自己所得", LaunderingAct, [LaunderingAct],
            "逐款對照第2條行為，區分一般消費、保管與法定洗錢行為。", "請依時間說明每筆款項如何移轉、兌換、持有、使用或交易及實際目的。"),
        new("MONEY_LAUNDERING_VALUE", "洗錢財物價額級距", "洗錢財物或財產上利益是否達新臺幣一億元", LaunderingPenalty, [LaunderingPenalty],
            "依第19條分別記錄達一億元與未達一億元路徑，金額未查明前不得補推。", "請提供計算範圍、幣別、估值基準、交易紀錄與合計方式。"),
        new("MONEY_LAUNDERING_ATTEMPT", "洗錢未遂", "洗錢著手而未既遂", LaunderingPenalty, [LaunderingPenalty],
            "另查未遂與著手，不將未遂併入既遂要件。", "請說明交易或處分進行到何階段及未完成原因。")
    ];

    public static IReadOnlyList<LegalElementDefinition> All => Elements;
}
