namespace Judicial3.Legal.Analysis;

/// <summary>
/// Evidence-law checks shared by offense analysis and question planning. These are process
/// elements, not candidate offenses and never establish admissibility or probative value by themselves.
/// </summary>
public static class EvidenceCatalog
{
    private static readonly LegalElementDefinition[] Elements =
    [
        new("EVIDENCE_ADMISSIBILITY", "證據能力", "證據是否依法取得並得作為判斷依據", "C0010001:154",
            ["C0010001:154", "C0010001:155", "C0010001:159"], "證據能力與證明力分開，未合法調查不得作為判斷依據。",
            "請說明資料由何人、何時、如何取得，以及是否有原件、合法調查或其他佐證。"),
        new("EVIDENCE_PROBATIVE_VALUE", "證明力", "證據對待證事實的證明程度", "C0010001:155",
            ["C0010001:155"], "由法院本於確信自由判斷，但不得違背經驗與論理法則；不得把證據能力等同證明力。",
            "請說明該資料能支持或削弱哪一項事實，以及有無矛盾或其他解釋。"),
        new("EVIDENCE_CONFESSION", "自白任意性與真實性", "自白非出於不正方法且與事實相符", "C0010001:156",
            ["C0010001:156"], "查強暴、脅迫、利誘、詐欺、疲勞訊問、違法羈押或其他不正方法及內容真實性。",
            "請說明陳述時的環境、方法與內容，以及是否存在影響自由陳述的因素。"),
        new("EVIDENCE_CORROBORATION", "自白補強證據", "自白不得作為有罪判決的唯一證據", "C0010001:156",
            ["C0010001:156"], "仍應調查其他必要證據以察其與事實是否相符；不能只有自白即結案。",
            "除陳述外，還有哪些獨立資料可相互印證或產生矛盾？"),
        new("EVIDENCE_HEARSAY", "傳聞證據與例外", "審判外言詞或書面陳述及其法定例外", "C0010001:159",
            ["C0010001:159"], "原則不得作為證據，需另查法定例外、簡式或簡易程序適用及各方意見，不把聽聞當親歷。",
            "請說明陳述者親自經歷或聽聞的內容，以及是否有法定例外或其他證據。"),
        new("EVIDENCE_DEFENDANT_METHOD", "被告有利證明方法", "被告得就被訴事實指出有利之證明方法", "C0010001:161-1",
            ["C0010001:161-1"], "被告指出有利證明方法應獨立保存，不能只記不利證據。",
            "對被訴事實可提出哪些有利文件、紀錄、證人或其他證明方法？"),
        new("EVIDENCE_PARTY_SCOPE", "當事人調查範圍與次序", "當事人、代理人、辯護人或輔佐人提出調查證據範圍、次序及方法", "C0010001:161-2",
            ["C0010001:161-2"], "保存各方提出的調查範圍與方法，避免只採單方面資料。",
            "各方認為還應調查哪些證據、次序與方法，是否有尚未處理的請求？")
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
