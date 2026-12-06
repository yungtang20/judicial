namespace Judicial3.Legal.Analysis;

/// <summary>Research-only elements for unlawful detention, coercion and their attempt checks.</summary>
public static class LibertyCoercionCatalog
{
    private const string DetentionStatute = "C0000001:302";
    private const string CoercionStatute = "C0000001:304";

    private static readonly LegalElementDefinition[] Elements =
    [
        new("LIBERTY_ILLEGAL_METHOD", "私行拘禁或其他非法方法", "以私行拘禁或其他非法方法限制他人", DetentionStatute,
            [DetentionStatute], "保存限制方法、場所、時間與依據，不把單純爭執或短暫攔阻自動等同非法拘禁。",
            "請依時間說明對方以什麼方法限制你或他人，包括場所、器具、言語與持續時間。"),
        new("LIBERTY_DEPRIVATION", "剝奪行動自由", "他人的行動自由遭到剝奪", DetentionStatute,
            [DetentionStatute], "具體確認能否離開、可活動範圍與限制程度，不由不舒服或不便直接推定自由遭剝奪。",
            "請說明當時能否離開、可活動範圍、實際受到哪些限制，以及限制持續多久。"),
        new("LIBERTY_ATTEMPT", "剝奪行動自由未遂", "已著手實行剝奪行動自由而未完成時，另查未遂", DetentionStatute,
            [DetentionStatute, "C0000001:25"], "區分準備、著手與自由實際遭剝奪；未遂是獨立審查，不當成既遂必填要件。",
            "請說明已進行到哪些具體限制行為、何時停止，以及對方實際能否自由行動。"),
        new("COERCION_METHOD", "強暴或脅迫", "以強暴或脅迫作為使人作為或妨害權利行使的方法", CoercionStatute,
            [CoercionStatute], "保存具體動作、言詞、力量與上下文，不與恐嚇危害安全或單純勸說混同。",
            "請完整說明對方的動作、言詞、力量與前後情境，以及你或他人如何受到影響。"),
        new("COERCION_ACT", "行無義務之事或妨害權利行使", "使人行無義務之事，或妨害人行使權利", CoercionStatute,
            [CoercionStatute], "分別查明被要求行為是否無義務，或受妨害的具體權利與行使方式；不從不悅或爭議直接推定。",
            "請說明對方要求你或他人做什麼、原本是否有義務，或哪一項權利如何受到妨害。"),
        new("COERCION_ATTEMPT", "強制未遂", "已著手以強暴脅迫實行強制而結果未完成時，另查未遂", CoercionStatute,
            [CoercionStatute, "C0000001:25"], "區分準備、著手與強制結果；未遂是獨立審查，不當成既遂必填要件。",
            "請說明強暴或脅迫進行到什麼程度、要求的結果是否發生，以及停止原因。")
    ];

    public static IReadOnlyList<LegalElementDefinition> All => Elements;
}
