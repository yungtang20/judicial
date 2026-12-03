using System.Text.Json;
using System.Text.Json.Nodes;
using Judicial3.Legal.Police;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class PoliceReviewTests
{
    private static Dictionary<string, string?> State(params (string Key, string Value)[] pairs) =>
        pairs.ToDictionary(pair => pair.Key, pair => (string?)pair.Value, StringComparer.Ordinal);

    [Fact]
    public void Report_does_not_become_a_complaint_and_requests_victim_scope_review()
    {
        ProcedureReviewResult result = ProcedureReview.Review(State(
            ("intake", "REPORT"), ("intake_form", "ORAL"), ("role", "VICTIM"),
            ("role_change_pending", "NO"), ("rights_expression", "NO"),
            ("voluntary_material_received", "YES")));

        var checks = result.Checkpoints.ToDictionary(row => row.Id, StringComparer.Ordinal);
        Assert.DoesNotContain("REVIEW_ORAL_RECORD", checks.Keys);
        Assert.Equal(new[] { "C0010001:242" }, checks["CLASSIFY_INTAKE"].SourceIds);
        Assert.Contains("VERIFY_COMPLAINT_REQUIREMENT", checks.Keys);
        Assert.Contains("VERIFY_CRIMINAL_SUSPICION", checks.Keys);
        Assert.DoesNotContain("VERIFY_REPORTING_CHANNEL", checks.Keys);
        Assert.Equal(new[] { "I0050005:3", "I0050005:12" }, checks["VERIFY_VICTIM_PROTECTION_NOTICE"].SourceIds);
        Assert.Contains("REVIEW_VOLUNTARY_MATERIAL_INVENTORY", checks.Keys);
        Assert.Equal(("RESEARCH_ONLY", "HUMAN_REVIEW_REQUIRED", "NOT_PERMITTED", "UNKNOWN", "NOT_VERIFIED"),
            (result.Status, result.LegalAssessment, result.ProductFieldUse, result.InternalSop, result.EventDateApplicability));
    }

    [Fact]
    public void Oral_complaint_includes_record_check_and_role_change_pauses_interview()
    {
        var state = State(
            ("intake", "COMPLAINT"), ("intake_form", "ORAL"), ("criminal_suspicion", "YES"),
            ("role", "WITNESS"), ("role_change_pending", "YES"), ("rights_expression", "NO"));
        var checks = ProcedureReview.Review(state).Checkpoints.ToDictionary(row => row.Id, StringComparer.Ordinal);
        Assert.Equal(new[] { "C0010001:242" }, checks["REVIEW_ORAL_RECORD"].SourceIds);
        Assert.Equal(new[] { "C0010001:230", "C0010001:231" }, checks["VERIFY_REPORTING_CHANNEL"].SourceIds);
        Assert.Contains("VERIFY_COMPLAINT_REQUIREMENT", checks.Keys);
        Assert.DoesNotContain("VERIFY_COMPLAINT_PERIOD", checks.Keys);
        Assert.Contains("C0010001:236-1", checks["VERIFY_COMPLAINT_STANDING"].SourceIds);
        Assert.Contains("PAUSE_INTERVIEW", checks.Keys);
        Assert.DoesNotContain("VERIFY_WITNESS_SCOPE", checks.Keys);

        state["role"] = "SUSPECT";
        state["role_change_pending"] = "NO";
        state["rights_expression"] = "UNKNOWN";
        Assert.Contains("PAUSE_INTERVIEW",
            ProcedureReview.Review(state).Checkpoints.Select(row => row.Id));

        state["rights_expression"] = "NO";
        var resumed = ProcedureReview.Review(state).Checkpoints.ToDictionary(row => row.Id, StringComparer.Ordinal);
        Assert.DoesNotContain("PAUSE_INTERVIEW", resumed.Keys);
        Assert.Equal(new[] { "C0010001:95", "C0010001:100-2" }, resumed["VERIFY_SUSPECT_NOTICE"].SourceIds);
    }

    [Fact]
    public void Required_complaint_checks_standing_and_period_without_deciding_validity()
    {
        var inferred = State(
            ("intake", "DENUNCIATION"), ("intake_form", "WRITTEN"), ("complaint_required", "YES"));
        ProcedureReviewResult result = ProcedureReview.Review(inferred);
        var checks = result.Checkpoints.ToDictionary(row => row.Id, StringComparer.Ordinal);
        Assert.Equal(new[] { "C0010001:242" }, checks["VERIFY_COMPLAINT_REQUIREMENT"].SourceIds);
        Assert.Subset(checks["VERIFY_COMPLAINT_STANDING"].SourceIds.ToHashSet(),
            new[] { "C0010001:232", "C0010001:233", "C0010001:236", "C0010001:236-1" }.ToHashSet());
        Assert.Equal(new[] { "C0010001:237" }, checks["VERIFY_COMPLAINT_PERIOD"].SourceIds);
        Assert.All(result.Checkpoints, row => Assert.Equal("HUMAN_REVIEW_REQUIRED", row.Status));
        Assert.Equal("NOT_VERIFIED", result.EventDateApplicability);

        inferred["complaint_required"] = "NO";
        var none = ProcedureReview.Review(inferred).Checkpoints.Select(row => row.Id).ToHashSet();
        Assert.Empty(none.Intersect(new[]
        {
            "VERIFY_COMPLAINT_REQUIREMENT", "VERIFY_COMPLAINT_STANDING", "VERIFY_COMPLAINT_PERIOD"
        }));
    }

    [Fact]
    public void Unknown_keys_and_invalid_vocabulary_fail_closed()
    {
        var unknownKey = State(("private_note", "合成"));
        Assert.Equal("INVALID_PROCEDURE_STATE",
            Assert.Throws<PoliceContractException>(() => ProcedureReview.Review(unknownKey)).Code);

        var badValue = State(("intake", "PHONE"));
        Assert.Equal("INVALID_PROCEDURE_STATE",
            Assert.Throws<PoliceContractException>(() => ProcedureReview.Review(badValue)).Code);

        var nullValue = new Dictionary<string, string?>(StringComparer.Ordinal) { ["role"] = null };
        Assert.Equal("INVALID_PROCEDURE_STATE",
            Assert.Throws<PoliceContractException>(() => ProcedureReview.Review(nullValue)).Code);
    }

    [Fact]
    public void Powers_contract_is_source_locked_and_research_only()
    {
        JsonObject result = Powers(Checks(("brought_to_duty_post", false), ("objection_raised", false)));
        Assert.Equal("RESEARCH_ONLY", Text(result, "status"));
        Assert.Equal("HUMAN_REVIEW_REQUIRED", Text(result, "legal_assessment"));
        Assert.Equal("NOT_PERMITTED", Text(result, "product_field_use"));
        Assert.Equal("UNKNOWN", Text(result, "internal_sop"));
        Assert.Equal("NOT_VERIFIED", Text(result, "event_date_applicability"));
        Assert.Equal(new[] { "D0080145:6", "D0080145:7", "D0080145:29" },
            result["required_review_source_ids"]!.AsArray().Select(item => item!.GetValue<string>()));
        Assert.False(result.ContainsKey("field_use"));
        Assert.Equal("SUPPORTED_BY_INPUT", Text(result["ground_screen"]!, "input_status"));
        Assert.Equal("SUPPORTED_BY_INPUT", Text(result["measure_screen"]!, "input_status"));
        Assert.Equal("NOT_APPLICABLE", Text(result["detention_screen"]!, "input_status"));
        Assert.False(result["detention_screen"]!["applicable"]!.GetValue<bool>());
        Assert.Equal("NOT_RAISED", Text(result["objection_screen"]!, "input_status"));
        Assert.Empty(result["checkpoints"]!.AsArray());
        Assert.Equal("以防止犯罪，或處理重大公共安全或社會秩序事件而有必要者為限",
            Text(result["ground_screen"]!["designation_review"]!, "scope_quote"));
        Assert.Contains("應於營業時間為之", Text(result["ground_screen"]!["premises_timing_review"]!, "quote"));
        Assert.StartsWith("因警察行使職權有違法或不當情事",
            Text(result["objection_screen"]!["quotes"]!.AsArray()[2]!, "quote"));

        var fields = result["checks"]!.AsArray().ToDictionary(row => Text(row!, "id"), StringComparer.Ordinal);
        Assert.Equal("D0080145:6", Text(fields["article_6_grounds"], "source_id"));
        Assert.Contains("得對於下列各款之人查證其身分", Text(fields["article_6_grounds"], "quote"));
        Assert.Equal("D0080145:29", Text(fields["objection_raised"], "source_id"));
        Assert.Contains("當場陳述理由，表示異議", Text(fields["objection_raised"], "quote"));
    }

    [Fact]
    public void Grounds_need_listed_reason_and_lawful_location()
    {
        JsonObject emptyGrounds = Powers(Checks(("article_6_grounds", Array.Empty<string>())));
        Assert.Equal("NOT_SUPPORTED_BY_INPUT", Text(emptyGrounds["ground_screen"]!, "input_status"));
        Assert.Equal(new[] { "VERIFY_ARTICLE_6_GROUND", "VERIFY_ARTICLE_7_MEASURE" },
            Ids(emptyGrounds["checkpoints"]!));

        JsonObject unlawful = Powers(Checks(("location_is_public_or_lawfully_entered", false)));
        Assert.Equal("NOT_SUPPORTED_BY_INPUT", Text(unlawful["ground_screen"]!, "input_status"));
        Assert.Equal("NOT_SUPPORTED_BY_INPUT", Text(unlawful["measure_screen"]!, "input_status"));
        Assert.Equal("HUMAN_REVIEW_REQUIRED", Text(unlawful, "legal_assessment"));

        JsonObject missing = Powers(BuildChecks([], "article_6_grounds"));
        Assert.Equal("MISSING_INPUT", Text(missing["ground_screen"]!, "input_status"));
        Assert.Equal("MISSING_INPUT", Text(missing["measure_screen"]!, "input_status"));
        Assert.Equal("HUMAN_REVIEW_REQUIRED", Text(missing, "legal_assessment"));
    }

    [Fact]
    public void Legal_assessment_stays_pending_for_supported_unsupported_and_missing_inputs()
    {
        JsonObject supported = Powers(Checks(
            ("article_6_grounds", new[] { "reasonable_suspicion_of_crime" }),
            ("article_7_measures", new[] { "ask_identity_data" })));
        JsonObject unsupported = Powers(Checks(
            ("article_6_grounds", Array.Empty<string>()),
            ("article_7_measures", Array.Empty<string>())));
        JsonObject missing = Powers(BuildChecks([], "article_6_grounds"));

        foreach (JsonObject result in new[] { supported, unsupported, missing })
        {
            Assert.Equal("HUMAN_REVIEW_REQUIRED", Text(result, "legal_assessment"));
            Assert.Equal("NOT_PERMITTED", Text(result, "product_field_use"));
            Assert.False(result.ContainsKey("field_use"));
        }
        Assert.Equal("SUPPORTED_BY_INPUT", Text(supported["ground_screen"]!, "input_status"));
        Assert.Equal("NOT_SUPPORTED_BY_INPUT", Text(unsupported["ground_screen"]!, "input_status"));
        Assert.Equal("MISSING_INPUT", Text(missing["ground_screen"]!, "input_status"));
    }

    [Fact]
    public void Designated_site_and_body_inspection_need_their_specific_facts()
    {
        JsonObject designated = Powers(Checks(("article_6_grounds", new[] { "designated_place_or_checkpoint" })));
        Assert.Equal("MISSING_INPUT", Text(designated["ground_screen"]!, "input_status"));
        JsonObject denied = Powers(Checks(
            ("article_6_grounds", new[] { "designated_place_or_checkpoint" }),
            ("designated_site_by_competent_supervisor", false)));
        Assert.Equal("NOT_SUPPORTED_BY_INPUT", Text(denied["ground_screen"]!, "input_status"));
        JsonObject approved = Powers(Checks(
            ("article_6_grounds", new[] { "designated_place_or_checkpoint" }),
            ("designated_site_by_competent_supervisor", true)));
        Assert.Equal("SUPPORTED_BY_INPUT", Text(approved["ground_screen"]!, "input_status"));
        Assert.Contains("VERIFY_DESIGNATED_SITE_AUTHORITY", Ids(approved["checkpoints"]!));

        string[] measures = ["demand_identity_document", "inspect_body_or_belongings"];
        Assert.Equal("MISSING_INPUT", Text(Powers(Checks(
            ("article_7_measures", measures)))["measure_screen"]!, "input_status"));
        Assert.Equal("NOT_SUPPORTED_BY_INPUT", Text(Powers(Checks(
            ("article_7_measures", measures), ("obvious_fact_of_carrying_harmful_object", false)))["measure_screen"]!,
            "input_status"));
        JsonObject inspection = Powers(Checks(
            ("article_7_measures", measures), ("obvious_fact_of_carrying_harmful_object", true)));
        Assert.Equal("SUPPORTED_BY_INPUT", Text(inspection["measure_screen"]!, "input_status"));
        Assert.Contains("VERIFY_BODY_INSPECTION_FACT", Ids(inspection["checkpoints"]!));
    }

    [Fact]
    public void Escort_to_post_checks_three_hour_force_and_notice_limits()
    {
        var compliant = new (string, object)[]
        {
            ("brought_to_duty_post", true), ("identity_unverifiable_by_questioning_or_document", true),
            ("resisted", true), ("used_coercion", true), ("elapsed_minutes_from_stop", 180),
            ("command_center_notified", true), ("designated_person_notified", true)
        };
        Assert.Equal("WITHIN_LISTED_LIMITS", Detention(Checks(compliant)));
        Assert.Equal("OUTSIDE_LISTED_LIMITS", Detention(Checks([.. compliant, ("elapsed_minutes_from_stop", 181)])));
        Assert.Equal("OUTSIDE_LISTED_LIMITS",
            Detention(Checks([.. compliant, ("resisted", false), ("used_coercion", true)])));
        Assert.Equal("WITHIN_LISTED_LIMITS", Detention(Checks([.. compliant, ("used_coercion", false)])));
        Assert.Equal("MISSING_INPUT", Detention(BuildChecks(compliant, "designated_person_notified")));
    }

    [Fact]
    public void Unrecorded_escort_and_objection_fail_closed()
    {
        JsonObject unrecorded = Powers(BuildChecks([], "brought_to_duty_post"));
        Assert.Equal("MISSING_INPUT", Text(unrecorded["detention_screen"]!, "input_status"));
        Assert.Null(unrecorded["detention_screen"]!["applicable"]);
        Assert.Contains("VERIFY_DUTY_POST_DETENTION", Ids(unrecorded["checkpoints"]!));

        JsonObject raised = Powers(Checks(("objection_raised", true)));
        Assert.Equal("STATUTORY_TEXT_REVIEW_REQUIRED", Text(raised["objection_screen"]!, "input_status"));
        Assert.Contains("REVIEW_OBJECTION_HANDLING", Ids(raised["checkpoints"]!));

        JsonObject notRecorded = Powers(BuildChecks([], "objection_raised"));
        Assert.Equal("NOT_RECORDED", Text(notRecorded["objection_screen"]!, "input_status"));
    }

    [Fact]
    public void Contract_rejects_unknown_keys_bad_vocabulary_and_types()
    {
        foreach (JsonObject payload in new[]
                 {
                     WithExtraKey(),
                     Data(version: null),
                     Violation(("article_6_grounds", new[] { "unlisted_reason" })),
                     Violation(("article_6_grounds", new[] { "reasonable_suspicion_of_crime", "reasonable_suspicion_of_crime" })),
                     Violation(("brought_to_duty_post", 1)),
                     Violation(("elapsed_minutes_from_stop", -1)),
                     Data(version: "2016-12-28")
                 })
        {
            Assert.Throws<PoliceContractException>(() => PolicePowersScreen.Review(payload));
        }
    }

    [Fact]
    public void Version_selection_is_required_without_any_input()
    {
        JsonObject result = PolicePowersScreen.Review(
            new JsonObject { ["published_version"] = null, ["checks"] = new JsonObject() });
        Assert.Equal("VERSION_SELECTION_REQUIRED", Text(result, "status"));
        Assert.Equal("HUMAN_REVIEW_REQUIRED", Text(result, "legal_assessment"));
        Assert.Equal("NOT_PERMITTED", Text(result, "product_field_use"));
        Assert.Equal("NOT_VERIFIED", Text(result, "event_date_applicability"));
    }

    private static JsonObject Checks(params (string Key, object Value)[] extra) =>
        BuildChecks(extra, null);

    private static JsonObject BuildChecks((string Key, object Value)[] extra, string? remove)
    {
        var checks = new JsonObject
        {
            ["location_is_public_or_lawfully_entered"] = true,
            ["article_6_grounds"] = new JsonArray("reasonable_suspicion_of_crime"),
            ["article_7_measures"] = new JsonArray("ask_identity_data"),
            ["brought_to_duty_post"] = false,
            ["objection_raised"] = false
        };
        foreach ((string key, object value) in extra)
            checks[key] = JsonSerializer.SerializeToNode(value);
        if (remove is not null)
            checks.Remove(remove);
        return checks;
    }

    private static JsonObject Powers(JsonObject checks) =>
        PolicePowersScreen.Review(new JsonObject { ["published_version"] = PolicePowersScreen.Version, ["checks"] = checks });

    private static string Detention(JsonObject checks) => Text(Powers(checks)["detention_screen"]!, "input_status");

    private static string Text(JsonNode? node, string property) =>
        (node ?? throw new InvalidOperationException("missing node"))[property]!.GetValue<string>();

    private static string[] Ids(JsonNode rows) =>
        rows.AsArray().Select(row => row!["id"]!.GetValue<string>()).ToArray();

    private static JsonObject Data(string? version) => new()
    {
        ["published_version"] = version,
        ["checks"] = Checks()
    };

    private static JsonObject Violation((string Key, object Value) pair) => Data(PolicePowersScreen.Version) is JsonObject data
        ? new JsonObject
        {
            ["published_version"] = data["published_version"]!.DeepClone(),
            ["checks"] = Checks(new[] { pair })
        }
        : throw new InvalidOperationException();

    private static JsonObject WithExtraKey() => new()
    {
        ["published_version"] = PolicePowersScreen.Version,
        ["checks"] = Checks(),
        ["private_note"] = "合成"
    };
}
