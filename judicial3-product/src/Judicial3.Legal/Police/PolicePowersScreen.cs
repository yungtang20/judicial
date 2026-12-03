using System.Text.Json;
using System.Text.Json.Nodes;

namespace Judicial3.Legal.Police;

/// <summary>
/// Offline port of the research-only identity-check screen. It only reports which listed facts
/// are supported by caller-supplied synthetic input; it never authorizes field action and never
/// treats a reported promulgation date as the effective date.
/// </summary>
public static class PolicePowersScreen
{
    public const string Article6 = "D0080145:6";
    public const string Article7 = "D0080145:7";
    public const string Article29 = "D0080145:29";
    public const string Version = "2011-04-27";
    public const int MaxDetentionMinutes = 180;

    public const string ResearchOnly = "RESEARCH_ONLY";
    public const string ProductFieldUseNotPermitted = "NOT_PERMITTED";
    public const string LegalAssessmentNotDetermined = "HUMAN_REVIEW_REQUIRED";
    public const string InternalSopUnknown = "UNKNOWN";
    public const string EventDateNotVerified = "NOT_VERIFIED";
    public const string HumanReviewRequired = "HUMAN_REVIEW_REQUIRED";

    private static readonly IReadOnlyDictionary<string, string> TextSha256 =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Article6] = "5a0860d8eeea925beb7b091106540095c2cd102273f5fdc7c0a47395922e99d6",
            [Article7] = "dfd0a3a2fdef1925d2c80a168260a43c41a3ca80e10774657a36d3bf3d9a5fb9",
            [Article29] = "a5775a74a5076e22c649a12ab8926a0336ecc1ebde6a3227c36548b556c487e5"
        };

    private const string PublicationRef =
        "中華民國一百年四月二十七日總統華總一義字第 10000079361 號令修正公布第 15 條條文";
    private const string SourceUrl = "https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=D0080145&flno=6";
    private const string DesignationQuote = "其指定應由警察機關主管長官為之";
    private const string DesignationScopeQuote = "以防止犯罪，或處理重大公共安全或社會秩序事件而有必要者為限";
    private const string PremisesTimingQuote = "警察進入公眾得出入之場所，應於營業時間為之，並不得任意妨礙其營業";
    private const string InspectionQuote = "若有明顯事實足認其有攜帶足以自殺、自傷或傷害他人生命或身體之物者";
    private const string ForceQuote = "帶往時非遇抗拒不得使用強制力";
    private const string TimeQuote = "其時間自攔停起，不得逾三小時";
    private const string NotifyQuote = "並應即向該管警察勤務指揮中心報告及通知其指定之親友或律師";
    private const string ObjectionQuote = "對警察依本法行使職權之方法、應遵守之程序或其他侵害利益之情事，得於警察行使職權時，當場陳述理由，表示異議";
    private const string ObjectionRecordQuote = "經義務人或利害關係人請求時，應將異議之理由製作紀錄交付之";
    private const string ObjectionRemedyQuote = "因警察行使職權有違法或不當情事，致損害其權益者，得依法提起訴願及行政訴訟";

    private static readonly IReadOnlyDictionary<string, string> Grounds =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["reasonable_suspicion_of_crime"] = "合理懷疑其有犯罪之嫌疑或有犯罪之虞者",
            ["known_information_about_crime"] = "有事實足認其對已發生之犯罪或即將發生之犯罪知情者",
            ["prevent_specific_danger_to_life_or_body"] =
                "有事實足認為防止其本人或他人生命、身體之具體危害，有查證其身分之必要者",
            ["staying_where_major_crime_prepared_or_offender_hidden"] =
                "滯留於有事實足認有陰謀、預備、著手實施重大犯罪或有人犯藏匿之處所者",
            ["no_residence_or_stay_permit"] = "滯留於應有停（居）留許可之處所，而無停（居）留許可者",
            ["designated_place_or_checkpoint"] = "行經指定公共場所、路段及管制站者"
        };

    private static readonly IReadOnlyDictionary<string, string> Measures =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["stop_person_vehicle_or_craft"] = "攔停人、車、船及其他交通工具",
            ["ask_identity_data"] = "詢問姓名、出生年月日、出生地、國籍、住居所及身分證統一編號等",
            ["demand_identity_document"] = "令出示身分證明文件",
            ["inspect_body_or_belongings"] = "若有明顯事實足認其有攜帶足以自殺、自傷或傷害他人生命或身體之物者，得檢查其身體及所攜帶之物"
        };

    private static readonly string[] BooleanChecks =
    [
        "location_is_public_or_lawfully_entered", "designated_site_by_competent_supervisor",
        "obvious_fact_of_carrying_harmful_object", "brought_to_duty_post",
        "identity_unverifiable_by_questioning_or_document", "resisted", "used_coercion",
        "command_center_notified", "designated_person_notified", "objection_raised"
    ];

    private static readonly string[] Checks =
    [
        "location_is_public_or_lawfully_entered", "article_6_grounds",
        "designated_site_by_competent_supervisor", "article_7_measures",
        "obvious_fact_of_carrying_harmful_object", "brought_to_duty_post",
        "identity_unverifiable_by_questioning_or_document", "resisted", "used_coercion",
        "elapsed_minutes_from_stop", "command_center_notified", "designated_person_notified",
        "objection_raised"
    ];

    private static readonly IReadOnlyDictionary<string, (string Source, string Quote)> Anchors =
        new Dictionary<string, (string Source, string Quote)>(StringComparer.Ordinal)
        {
            ["location_is_public_or_lawfully_entered"] = (Article6, "警察於公共場所或合法進入之場所"),
            ["article_6_grounds"] = (Article6, "得對於下列各款之人查證其身分"),
            ["designated_site_by_competent_supervisor"] = (Article6, DesignationQuote),
            ["article_7_measures"] = (Article7, "為查證人民身分，得採取下列之必要措施"),
            ["obvious_fact_of_carrying_harmful_object"] = (Article7, InspectionQuote),
            ["brought_to_duty_post"] = (Article7, "警察得將該人民帶往勤務處所查證"),
            ["identity_unverifiable_by_questioning_or_document"] = (Article7, "顯然無法查證身分時"),
            ["resisted"] = (Article7, ForceQuote),
            ["used_coercion"] = (Article7, ForceQuote),
            ["elapsed_minutes_from_stop"] = (Article7, TimeQuote),
            ["command_center_notified"] = (Article7, "應即向該管警察勤務指揮中心報告"),
            ["designated_person_notified"] = (Article7, "通知其指定之親友或律師"),
            ["objection_raised"] = (Article29, ObjectionQuote)
        };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static JsonObject Review(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            throw new PoliceContractException("EXPECTED_SYNTHETIC_POLICE_POWERS_FIELDS");
        }
        return Review(parsed);
    }

    public static JsonObject Review(JsonNode? root)
    {
        if (root is not JsonObject data ||
            data.Count != 2 ||
            !data.TryGetPropertyValue("published_version", out JsonNode? versionNode) ||
            !data.TryGetPropertyValue("checks", out JsonNode? checksNode) ||
            checksNode is not JsonObject checks)
        {
            throw new PoliceContractException("EXPECTED_SYNTHETIC_POLICE_POWERS_FIELDS");
        }

        string? version = versionNode is null
            ? null
            : versionNode is JsonValue value && value.TryGetValue(out string? text) ? text : null;
        JsonObject report = BaseReport();

        if (version is null && checks.Count == 0)
        {
            report["status"] = "VERSION_SELECTION_REQUIRED";
            return report;
        }
        if (version != Version)
            throw new PoliceContractException("UNSUPPORTED_PUBLICATION_VERSION");

        ValidateChecks(checks);

        bool? Bool(string key) =>
            checks.TryGetPropertyValue(key, out JsonNode? node) && node is not null
                ? node.GetValue<bool>()
                : null;
        string[]? List(string key) =>
            checks.TryGetPropertyValue(key, out JsonNode? node) && node is not null
                ? node.AsArray().Select(item => item!.GetValue<string>()).ToArray()
                : null;
        long? Elapsed() =>
            checks.TryGetPropertyValue("elapsed_minutes_from_stop", out JsonNode? node) && node is not null
                ? long.Parse(node.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture)
                : null;

        JsonObject groundScreen = GroundScreen(Bool, List);
        bool? groundSupported = Supported(groundScreen["input_status"]!.GetValue<string>());
        JsonObject measureScreen = MeasureScreen(Bool, List, groundSupported);
        JsonObject detentionScreen = DetentionScreen(Bool, Elapsed);
        JsonObject objectionScreen = ObjectionScreen(Bool);

        var checkRows = new JsonArray();
        foreach (string key in Checks)
        {
            (string source, string quote) = Anchors[key];
            checkRows.Add(new JsonObject
            {
                ["id"] = key,
                ["source_id"] = source,
                ["quote"] = quote,
                ["reported_value"] = checks.TryGetPropertyValue(key, out JsonNode? node) ? node?.DeepClone() : null
            });
        }

        var checkpoints = new JsonArray();
        void Require(string code, params string[] sourceIds) => checkpoints.Add(new JsonObject
        {
            ["id"] = code,
            ["status"] = HumanReviewRequired,
            ["source_ids"] = new JsonArray(sourceIds.Select(id => (JsonNode?)JsonValue.Create(id)).ToArray())
        });

        if (groundScreen["input_status"]!.GetValue<string>() != "SUPPORTED_BY_INPUT")
            Require("VERIFY_ARTICLE_6_GROUND", Article6);
        if ((List("article_6_grounds") ?? []).Contains("designated_place_or_checkpoint", StringComparer.Ordinal))
            Require("VERIFY_DESIGNATED_SITE_AUTHORITY", Article6);
        if (measureScreen["input_status"]!.GetValue<string>() != "SUPPORTED_BY_INPUT")
            Require("VERIFY_ARTICLE_7_MEASURE", Article7);
        if ((List("article_7_measures") ?? []).Contains("inspect_body_or_belongings", StringComparer.Ordinal))
            Require("VERIFY_BODY_INSPECTION_FACT", Article7);
        if (detentionScreen["applicable"] is not JsonValue applicable ||
            !applicable.TryGetValue(out bool brought) || brought)
            Require("VERIFY_DUTY_POST_DETENTION", Article7);
        if (Bool("objection_raised") is true)
            Require("REVIEW_OBJECTION_HANDLING", Article29);

        report["legal_assessment"] = LegalAssessmentNotDetermined;
        report["published_version"] = Version;
        report["publication_ref"] = PublicationRef;
        report["source_url"] = SourceUrl;
        report["article_text_sha256"] = new JsonObject(
            TextSha256.Select(pair => KeyValuePair.Create(pair.Key, (JsonNode?)JsonValue.Create(pair.Value))));
        report["checks"] = checkRows;
        report["ground_screen"] = groundScreen;
        report["measure_screen"] = measureScreen;
        report["detention_screen"] = detentionScreen;
        report["objection_screen"] = objectionScreen;
        report["checkpoints"] = checkpoints;
        return report;
    }

    public static string ToJson(JsonObject report) => report.ToJsonString(JsonOptions);


    private static JsonObject BaseReport() => new()
    {
        ["status"] = ResearchOnly,
        ["product_field_use"] = ProductFieldUseNotPermitted,
        ["legal_assessment"] = LegalAssessmentNotDetermined,
        ["internal_sop"] = InternalSopUnknown,
        ["event_date_applicability"] = EventDateNotVerified,
        ["required_review_source_ids"] = new JsonArray(Article6, Article7, Article29)
    };

    private static void ValidateChecks(JsonObject checks)
    {
        foreach ((string key, JsonNode? node) in checks)
        {
            if (!Checks.Contains(key, StringComparer.Ordinal))
                throw new PoliceContractException("INVALID_POLICE_POWERS_CHECKS");
            if (BooleanChecks.Contains(key, StringComparer.Ordinal) && node is not null && (node is not JsonValue || !node.GetValueKind().Equals(JsonValueKind.True) && !node.GetValueKind().Equals(JsonValueKind.False)))
                throw new PoliceContractException("INVALID_POLICE_POWERS_CHECKS");
        }

        foreach ((string key, IReadOnlyDictionary<string, string> vocabulary) in
                 new[] { ("article_6_grounds", Grounds), ("article_7_measures", Measures) })
        {
            if (!checks.TryGetPropertyValue(key, out JsonNode? node) || node is null)
                continue;
            if (node is not JsonArray array)
                throw new PoliceContractException("INVALID_POLICE_POWERS_CHECKS");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonNode? item in array)
            {
                if (item is not JsonValue value || !value.TryGetValue(out string? text) ||
                    !vocabulary.ContainsKey(text) || !seen.Add(text))
                    throw new PoliceContractException("INVALID_POLICE_POWERS_CHECKS");
            }
        }

        if (checks.TryGetPropertyValue("elapsed_minutes_from_stop", out JsonNode? elapsed) && elapsed is not null)
        {
            if (elapsed is not JsonValue value || value.GetValueKind() != JsonValueKind.Number ||
                !long.TryParse(value.ToJsonString(), System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out long minutes) || minutes < 0)
                throw new PoliceContractException("INVALID_ELAPSED_MINUTES");
        }
    }

    private static JsonObject GroundScreen(Func<string, bool?> getBool, Func<string, string[]?> getList)
    {
        bool? location = getBool("location_is_public_or_lawfully_entered");
        string[]? grounds = getList("article_6_grounds");
        bool? designation = getBool("designated_site_by_competent_supervisor");
        bool? supported;
        if (grounds is null || location is null)
            supported = null;
        else if (grounds.Length == 0 || location is false)
            supported = false;
        else if (grounds.Contains("designated_place_or_checkpoint", StringComparer.Ordinal))
            supported = designation;
        else
            supported = true;

        var groundRows = new JsonArray();
        foreach (string key in grounds ?? [])
        {
            groundRows.Add(new JsonObject
            {
                ["id"] = key, ["source_id"] = Article6, ["quote"] = Grounds[key]
            });
        }

        return new JsonObject
        {
            ["input_status"] = Status(supported),
            ["grounds"] = groundRows,
            ["designation_review"] = new JsonObject
            {
                ["status"] = "STATUTORY_TEXT_REVIEW_REQUIRED",
                ["source_id"] = Article6,
                ["quote"] = DesignationQuote,
                ["scope_quote"] = DesignationScopeQuote
            },
            ["premises_timing_review"] = new JsonObject
            {
                ["status"] = "STATUTORY_TEXT_REVIEW_REQUIRED",
                ["source_id"] = Article6,
                ["quote"] = PremisesTimingQuote
            }
        };
    }

    private static JsonObject MeasureScreen(Func<string, bool?> getBool, Func<string, string[]?> getList,
        bool? groundSupported)
    {
        string[]? measures = getList("article_7_measures");
        bool? supported;
        if (measures is null)
            supported = null;
        else if (measures.Length == 0)
            supported = false;
        else if (measures.Contains("inspect_body_or_belongings", StringComparer.Ordinal))
            supported = getBool("obvious_fact_of_carrying_harmful_object");
        else
            supported = true;

        var measureRows = new JsonArray();
        foreach (string key in measures ?? [])
        {
            measureRows.Add(new JsonObject
            {
                ["id"] = key, ["source_id"] = Article7, ["quote"] = Measures[key]
            });
        }

        return new JsonObject
        {
            ["input_status"] = Status(Both(groundSupported, supported)),
            ["measures"] = measureRows,
            ["inspection_review"] = new JsonObject
            {
                ["status"] = "STATUTORY_TEXT_REVIEW_REQUIRED",
                ["source_id"] = Article7,
                ["quote"] = InspectionQuote
            }
        };
    }

    private static JsonObject DetentionScreen(Func<string, bool?> getBool, Func<long?> getElapsed)
    {
        bool? brought = getBool("brought_to_duty_post");
        var limits = new JsonArray
        {
            new JsonObject { ["source_id"] = Article7, ["quote"] = ForceQuote },
            new JsonObject { ["source_id"] = Article7, ["quote"] = TimeQuote },
            new JsonObject { ["source_id"] = Article7, ["quote"] = NotifyQuote }
        };
        if (brought is false)
            return new JsonObject
            {
                ["applicable"] = false, ["input_status"] = "NOT_APPLICABLE", ["limits"] = limits
            };

        long? elapsed = getElapsed();
        if (brought is null)
            return new JsonObject
            {
                ["applicable"] = null,
                ["input_status"] = "MISSING_INPUT",
                ["elapsed_minutes_from_stop"] = elapsed,
                ["limits"] = limits
            };

        bool? coercion = getBool("used_coercion");
        bool? resisted = getBool("resisted");
        bool? forceOk = coercion is false ? true : coercion is null ? null : resisted;
        bool? within = Both(
            getBool("identity_unverifiable_by_questioning_or_document"),
            forceOk,
            elapsed is null ? null : elapsed <= MaxDetentionMinutes,
            getBool("command_center_notified"),
            getBool("designated_person_notified"));
        return new JsonObject
        {
            ["applicable"] = true,
            ["input_status"] = within switch
            {
                true => "WITHIN_LISTED_LIMITS",
                false => "OUTSIDE_LISTED_LIMITS",
                null => "MISSING_INPUT"
            },
            ["elapsed_minutes_from_stop"] = elapsed,
            ["max_minutes"] = MaxDetentionMinutes,
            ["limits"] = limits
        };
    }

    private static JsonObject ObjectionScreen(Func<string, bool?> getBool)
    {
        bool? raised = getBool("objection_raised");
        var quotes = new JsonArray();
        foreach (string quote in new[] { ObjectionQuote, ObjectionRecordQuote, ObjectionRemedyQuote })
            quotes.Add(new JsonObject { ["source_id"] = Article29, ["quote"] = quote });
        return new JsonObject
        {
            ["input_status"] = raised switch
            {
                true => "STATUTORY_TEXT_REVIEW_REQUIRED",
                false => "NOT_RAISED",
                null => "NOT_RECORDED"
            },
            ["quotes"] = quotes
        };
    }

    private static bool? Both(params bool?[] values) =>
        values.Contains(false) ? false : values.Contains(null) ? null : true;

    private static string Status(bool? value) => value switch
    {
        true => "SUPPORTED_BY_INPUT",
        false => "NOT_SUPPORTED_BY_INPUT",
        null => "MISSING_INPUT"
    };

    private static bool? Supported(string status) => status switch
    {
        "SUPPORTED_BY_INPUT" => true,
        "NOT_SUPPORTED_BY_INPUT" => false,
        _ => null
    };
}
