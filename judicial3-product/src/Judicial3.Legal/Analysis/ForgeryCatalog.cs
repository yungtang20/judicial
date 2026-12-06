namespace Judicial3.Legal.Analysis;

/// <summary>Research-only elements for private/public documents, their exercise, seals and signatures.</summary>
public static class ForgeryCatalog
{
    private const string PrivateDocumentStatute = "C0000001:210";
    private const string PublicDocumentStatute = "C0000001:211";
    private const string ExerciseStatute = "C0000001:216";
    private const string SealStatute = "C0000001:217";

    private static readonly LegalElementDefinition[] Elements =
    [
        new("PRIVATE_DOCUMENT_OBJECT", "私文書", "涉案文件屬私文書", PrivateDocumentStatute,
            [PrivateDocumentStatute], "保存文件原本、名義人、製作原因與用途，與公文書分流，不以文件外觀或稱謂直接定性。",
            "請提供文件原本或影像，並說明名義人、製作原因、交付對象與用途。"),
        new("PRIVATE_DOCUMENT_ALTERATION", "偽造或變造私文書", "有偽造或變造私文書之行為", PrivateDocumentStatute,
            [PrivateDocumentStatute], "分別保存無權製作、冒名、既有文件內容遭更動等事證，不因文件錯誤或爭議直接推定偽變造。",
            "請說明文件由誰、何時、如何製作或更動，並指出原始內容、變動部分與授權情形。"),
        new("PRIVATE_DOCUMENT_DAMAGE_RISK", "私文書足以生損害", "偽造或變造私文書足以生損害於公眾或他人", PrivateDocumentStatute,
            [PrivateDocumentStatute], "保存文件用途、影響對象與可能損害，不以文件偽變造本身代替損害危險審查。",
            "請說明文件用於什麼事項、可能影響誰，以及可能造成何種權益損害。"),
        new("PUBLIC_DOCUMENT_OBJECT", "公文書", "涉案文件屬公文書", PublicDocumentStatute,
            [PublicDocumentStatute], "保存製作機關、職務依據、文件原本與用途，與私文書分流，不因有機關名稱或格式就直接定性。",
            "請提供文件原本或影像，並說明製作機關、承辦人、職務依據、交付對象與用途。"),
        new("PUBLIC_DOCUMENT_ALTERATION", "偽造或變造公文書", "有偽造或變造公文書之行為", PublicDocumentStatute,
            [PublicDocumentStatute], "保存無權製作、冒用機關或公務員、既有公文書內容遭更動等事證，不由格式相似直接推定。",
            "請說明公文書由誰、何時、如何製作或更動，並指出原始內容、變動部分與職務權限。"),
        new("PUBLIC_DOCUMENT_DAMAGE_RISK", "公文書足以生損害", "偽造或變造公文書足以生損害於公眾或他人", PublicDocumentStatute,
            [PublicDocumentStatute], "保存公文書用途、公信力影響、對象與可能損害，不以文件偽變造本身代替損害危險審查。",
            "請說明公文書用於什麼公務或權益事項、可能影響誰，以及可能造成何種損害。"),
        new("DOCUMENT_EXERCISE_RANGE", "行使客體屬法定文書範圍", "行使之客體屬第210條至第215條所列文書", ExerciseStatute,
            [ExerciseStatute], "先確認文件對應的條文與偽變造或登載不實類型，再審查行使；不把任何文件都納入。",
            "請提供所行使的文件，並說明其種類、名義人、製作經過及主張涉及的文書條文。"),
        new("DOCUMENT_EXERCISE", "行使文書", "有行使第210條至第215條文書之行為", ExerciseStatute,
            [ExerciseStatute], "保存提出、交付、出示與主張文件內容的對象、時間和用途，不把單純持有自動視為行使。",
            "請說明文件在何時向誰提出、交付或出示，用於什麼目的，以及對方如何處理。"),
        new("SEAL_OBJECT", "印章印文或署押", "涉案客體為印章、印文或署押", SealStatute,
            [SealStatute], "保存實體印章、印文、簽名或符號及其對應名義人，區分印章與印文，不以圖像相似直接認定。",
            "請提供印章、印文或署押影像，並說明對應名義人、通常用途及保管情形。"),
        new("SEAL_FORGERY_ACT", "偽造印章印文或署押", "有偽造印章、印文或署押之行為", SealStatute,
            [SealStatute], "保存製作、冒名、複製與授權事證，與盜用既有真品分流。",
            "請說明印章、印文或署押由誰、何時、如何製作，以及是否獲得名義人授權。"),
        new("SEAL_MISUSE_ACT", "盜用印章印文或署押", "有盜用印章、印文或署押之行為", SealStatute,
            [SealStatute], "保存既有真品的取得、使用、授權與保管事證，與偽造行為分流。",
            "請說明既有印章、印文或署押由誰保管、如何取得及使用，以及名義人是否同意。"),
        new("SEAL_DAMAGE_RISK", "印章印文署押足以生損害", "偽造或盜用印章、印文或署押足以生損害於公眾或他人", SealStatute,
            [SealStatute], "保存使用場合、影響對象與可能損害，不以偽造或盜用本身代替損害危險審查。",
            "請說明印章、印文或署押用於什麼事項、可能影響誰，以及可能造成何種損害。")
    ];

    public static IReadOnlyList<LegalElementDefinition> All => Elements;
}
