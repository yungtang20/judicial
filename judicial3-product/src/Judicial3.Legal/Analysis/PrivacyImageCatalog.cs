namespace Judicial3.Legal.Analysis;

/// <summary>Research-only elements for voyeurism, sexual images and synthetic sexual images.</summary>
public static class PrivacyImageCatalog
{
    private const string Voyeurism = "C0000001:315-1";
    private const string Recording = "C0000001:319-1";
    private const string ForcedRecording = "C0000001:319-2";
    private const string Distribution = "C0000001:319-3";
    private const string Synthetic = "C0000001:319-4";

    private static readonly LegalElementDefinition[] Elements =
    [
        new("PRIVATE_ACTIVITY", "非公開活動與隱私期待", "他人非公開之活動、言論、談話或身體隱私部位", Voyeurism, [Voyeurism],
            "查明活動是否非公開、場所及合理隱私期待，不僅以地點名稱判斷。", "請說明活動、場所、在場人、遮蔽與是否可被一般人觀察。"),
        new("VOYEURISM_TOOL", "工具窺視竊聽竊錄", "無故以工具或設備窺視、竊聽或竊錄", Voyeurism, [Voyeurism],
            "查明工具、實際擷取內容及無正當理由，區分目睹與設備記錄。", "請說明使用何種設備、如何設置、記錄到什麼及保存位置。"),
        new("VOYEURISM_NO_CAUSE", "窺視竊錄無正當理由", "無故實施窺視、竊聽或竊錄", Voyeurism, [Voyeurism],
            "保存同意、職務或其他正當理由主張與反證。", "請說明是否同意及有無職務、安全或其他正當原因。"),
        new("SEX_IMAGE", "性影像內容", "性交或猥褻行為之照片、錄影、電磁紀錄或其他影像", Recording, [Recording],
            "確認內容是否為法定性影像，不在問句中要求重述不必要細節。", "請提供影像形式、拍攝時間、來源及保存位置，無須在回答中展示影像。"),
        new("IMAGE_RECORD_NO_CONSENT", "未經同意攝錄性影像", "未經他人同意攝錄其性影像", Recording, [Recording],
            "查明拍攝前及拍攝時是否同意，散布同意不得倒推拍攝同意。", "請說明是否知道或被同意拍攝、同意方式、範圍及是否撤回。"),
        new("IMAGE_NO_CAUSE", "性影像行為無正當理由", "無故攝錄、持有或散布性影像", Recording, [Recording],
            "查明法定例外、被害人同意或其他正當理由，不預設成立。", "請說明拍攝或傳播原因、授權範圍及相關證明。"),
        new("FORCED_IMAGE_RECORD", "強制攝錄性影像", "以強制方法攝錄他人性影像", ForcedRecording, [ForcedRecording],
            "區分未經同意與以強制方法攝錄，分別保存事證。", "請說明拍攝過程中使用的強制方法、時間及對方反應。"),
        new("IMAGE_COERCION_METHOD", "性影像強制方法", "強暴、脅迫、恐嚇、藥劑、催眠術或他法違反意願", ForcedRecording, [ForcedRecording],
            "查明具體強制手段及違反本人意願，不僅以事後不悅推定。", "請說明具體言行、藥物或其他手段，以及如何表示拒絕或無法表達。"),
        new("IMAGE_DISTRIBUTION_NO_CONSENT", "未經同意散布性影像", "未經他人同意而散布、播送、交付、公然陳列或以他法供人觀覽", Distribution, [Distribution],
            "分別查明拍攝同意與散布同意、散布對象及範圍。", "請說明是否同意傳給特定人或公開、實際傳播方式與受眾。"),
        new("IMAGE_DISTRIBUTION_ACT", "性影像傳播行為", "散布、播送、交付、公然陳列或以他法供人觀覽", Distribution, [Distribution],
            "查明帳號、平台、時間、對象與實際控制，不從轉傳結果推定原始行為人。", "請提供連結、訊息、貼文或交付紀錄及可辨識的時間與帳號。"),
        new("SYNTHETIC_IMAGE", "科技合成性影像", "以電腦合成或其他科技方法製作關於他人之性影像", Synthetic, [Synthetic],
            "查明影像是否涉及可識別他人及合成方法，區分原始拍攝影像。", "請說明影像來源、合成方式、涉及對象與可識別特徵。"),
        new("SYNTHETIC_IMAGE_ACT", "合成性影像製作或傳播", "製作、散布、播送、交付、公然陳列或以他法供人觀覽合成性影像", Synthetic, [Synthetic],
            "分別記錄製作與各種傳播行為，不將持有單獨視為本候選成立。", "請說明誰製作、誰傳播、使用何種平台及傳播範圍。"),
        new("IMAGE_DAMAGE_RISK", "性影像損害風險", "有致生損害於他人之虞", Synthetic, [Synthetic],
            "查明名譽、隱私、生活或其他具體損害風險，不預設實際損害已發生。", "請說明影像流布可能造成的具體影響、已知反應與可核對資料。")
    ];

    public static IReadOnlyList<LegalElementDefinition> All => Elements;
}
