namespace Judicial3.Legal.Analysis;

/// <summary>Research-only elements for alcohol/drug driving and the distinct road administrative limit.</summary>
public static class PublicDangerCatalog
{
    private const string DrivingStatute = "C0000001:185-3";
    private const string RoadAdminStatute = "K0040013:114";

    private static readonly LegalElementDefinition[] Elements =
    [
        new("DRIVING_POWERED_VEHICLE", "駕駛動力交通工具", "有駕駛動力交通工具之行為", DrivingStatute,
            [DrivingStatute], "確認實際駕駛人、交通工具、時間與路線，不因車主或在場身分直接推定駕駛。",
            "請依時間說明誰在何處駕駛哪一種動力交通工具，以及起訖路線與可核對資料。"),
        new("ALCOHOL_CONCENTRATION_THRESHOLD", "刑事酒精濃度門檻", "吐氣或血液酒精濃度達刑事條文所定門檻", DrivingStatute,
            [DrivingStatute], "依行為時條文及檢測資料核對刑事門檻；道路行政門檻另列，不得混用或相互替代。",
            "請提供吐氣或血液檢測的時間、方式、數值、儀器或檢驗文件。"),
        new("ALCOHOL_IMPAIRED_DRIVING", "酒類致不能安全駕駛", "有其他情事足認服用酒類或其他相類之物，致不能安全駕駛", DrivingStatute,
            [DrivingStatute], "此為酒精濃度路徑以外的獨立路徑；保存飲用、駕駛能力與觀察事證，不僅以飲酒或單一數值補推。",
            "請說明飲用酒類或其他相類之物的時間、種類，以及駕駛時的操控、反應與可觀察情況。"),
        new("DRUG_CONCENTRATION_THRESHOLD", "毒品品項及公告濃度", "尿液或血液所含毒品、麻醉藥品或其他相類之物或其代謝物達行政院公告品項及濃度值以上", DrivingStatute,
            [DrivingStatute], "核對檢體、品項、代謝物、濃度及行為時行政院公告；公告版本未核對前不得補推。",
            "請提供尿液或血液檢驗的品項、代謝物、濃度、檢驗方法、採樣時間及保管資料。"),
        new("DRUG_IMPAIRED_DRIVING", "毒品致不能安全駕駛", "有其他情事足認施用毒品、麻醉藥品或其他相類之物，致不能安全駕駛", DrivingStatute,
            [DrivingStatute], "此為公告品項濃度路徑以外的獨立路徑；保存施用、駕駛能力與觀察事證，不從檢出物質直接推定不能安全駕駛。",
            "請說明施用物質、時間，以及駕駛時的操控、反應與可觀察情況。"),
        new("ROAD_ADMIN_ALCOHOL_LIMIT", "道路行政酒精門檻", "汽車駕駛人飲用酒類或其他類似物後達道路行政不得駕車門檻", RoadAdminStatute,
            [RoadAdminStatute], "道路行政不得駕車門檻與刑事酒精濃度門檻分開記錄；不得以行政門檻取代刑事要件或反向排除行政責任。",
            "請提供適用道路行政門檻時所依據的檢測與駕駛人資料；刑事與行政判準請分別標示。")
    ];

    public static IReadOnlyList<LegalElementDefinition> All => Elements;
}
