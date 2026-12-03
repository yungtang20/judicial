using System.Text.Json.Nodes;
using Judicial3.Legal.Sources;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class LawHistoryTests
{
    private static JsonObject Response(string current = "合成新條文。")
    {
        return new JsonObject
        {
            ["success"] = true,
            ["law"] = new JsonObject { ["pcode"] = "A0000001" },
            ["source_url"] = "https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=A0000001&flno=3-1",
            ["articles"] = new JsonArray(new JsonObject { ["number"] = "3-1", ["content"] = current }),
            ["article_history"] = new JsonObject
            {
                ["available"] = true,
                ["partial"] = true,
                ["article_no"] = "3-1",
                ["revision_count"] = 2,
                ["source_url"] = "https://law.moj.gov.tw/LawClass/LawOldVerList.aspx?pcode=A0000001",
                ["revisions"] = new JsonArray(
                    new JsonObject { ["lnndate"] = "20250201", ["content"] = "合成新\r\n條文。" },
                    new JsonObject { ["lnndate"] = "20250101", ["content"] = "合成舊條文。" })
            }
        };
    }

    [Fact]
    public void History_indexes_promulgation_records_without_becoming_effective_dates()
    {
        JsonObject result = LawHistory.Verify("A0000001:3-1", Response());
        Assert.Equal("SOURCE_REPORTED_PARTIAL_HISTORY", Text(result, "status"));
        Assert.Equal("NOT_VERIFIED", Text(result, "event_date_applicability"));
        Assert.Equal("NOT_VERIFIED", Text(result, "effective_dates"));
        Assert.Equal("CALLER_SUPPLIED_NOT_AUTHENTICATED", Text(result, "response_origin"));
        Assert.True(result["source_reports_partial_history"]!.GetValue<bool>());
        JsonArray versions = result["versions"]!.AsArray();
        Assert.Equal(new[] { "20250101", "20250201" },
            versions.Select(row => Text(row!, "reported_promulgation_date")));
        Assert.False(versions[0]!["matches_current_response_text"]!.GetValue<bool>());
        Assert.True(versions[1]!["matches_current_response_text"]!.GetValue<bool>());
        Assert.NotEqual(Text(versions[1]!, "text_sha256"), Text(versions[1]!, "compact_text_sha256"));
    }

    [Fact]
    public void Latest_history_text_mismatch_is_reported_without_guessing_validity()
    {
        JsonObject result = LawHistory.Verify("A0000001:3-1", Response("合成舊條文。"));
        Assert.Equal("LATEST_HISTORY_TEXT_DIFFERS", Text(result, "status"));
        Assert.True(result["source_reports_partial_history"]!.GetValue<bool>());
        Assert.Equal(new[] { true, false }, result["versions"]!.AsArray()
            .Select(row => row!["matches_current_response_text"]!.GetValue<bool>()));
    }

    [Fact]
    public void Article_identity_must_match_the_source_id()
    {
        JsonObject wrongUrl = Response();
        wrongUrl["source_url"] = "https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=A0000001&flno=3";
        JsonObject urlResult = LawHistory.Verify("A0000001:3-1", wrongUrl);
        Assert.Equal("SOURCE_IDENTITY_MISMATCH", Text(urlResult, "status"));
        Assert.Empty(urlResult["versions"]!.AsArray());

        JsonObject wrongArticle = Response();
        wrongArticle["article_history"]!.AsObject()["article_no"] = "3";
        JsonObject articleResult = LawHistory.Verify("A0000001:3-1", wrongArticle);
        Assert.Equal("SOURCE_IDENTITY_MISMATCH", Text(articleResult, "status"));
        Assert.Empty(articleResult["versions"]!.AsArray());

        JsonObject spoofed = Response();
        spoofed["source_url"] = "https://law.moj.gov.tw.example.invalid/LawClass/LawAll.aspx?pcode=A0000001";
        Assert.Equal("SOURCE_IDENTITY_MISMATCH", Text(LawHistory.Verify("A0000001:3-1", spoofed), "status"));
    }

    [Fact]
    public void Missing_or_inconsistent_retrieval_fails_closed()
    {
        JsonObject failed = Response();
        failed["success"] = false;
        Assert.Equal("RETRIEVAL_FAILED", Text(LawHistory.Verify("A0000001:3-1", failed), "status"));

        JsonObject unavailable = Response();
        unavailable["article_history"]!.AsObject()["available"] = false;
        Assert.Equal("HISTORY_UNAVAILABLE", Text(LawHistory.Verify("A0000001:3-1", unavailable), "status"));

        JsonObject inconsistent = Response();
        inconsistent["article_history"]!.AsObject()["revision_count"] = 1;
        Assert.Equal("HISTORY_RECORDS_UNAVAILABLE_OR_INCONSISTENT",
            Text(LawHistory.Verify("A0000001:3-1", inconsistent), "status"));

        JsonObject missingCurrent = Response();
        missingCurrent["articles"] = new JsonArray();
        Assert.Equal("CURRENT_RECORD_UNAVAILABLE",
            Text(LawHistory.Verify("A0000001:3-1", missingCurrent), "status"));

        JsonObject invalidDay = Response();
        invalidDay["article_history"]!.AsObject()["revisions"]!.AsArray()[0]!.AsObject()["lnndate"] = "20250230";
        Assert.Equal("INVALID_HISTORICAL_VERSION",
            Assert.Throws<LawSourcesException>(() => LawHistory.Verify("A0000001:3-1", invalidDay)).Code);

        JsonObject duplicateDay = Response();
        duplicateDay["article_history"]!.AsObject()["revisions"]!.AsArray()[1]!.AsObject()["lnndate"] = "20250201";
        Assert.Equal("INVALID_HISTORICAL_VERSION",
            Assert.Throws<LawSourcesException>(() => LawHistory.Verify("A0000001:3-1", duplicateDay)).Code);
    }

    [Fact]
    public void Invalid_source_ids_are_rejected_before_reading_the_response()
    {
        foreach (string sourceId in new[] { "A0000001", "a0000001:3-1", "A0000001:3-1-1", "A0000001:x" })
        {
            Assert.Equal("INVALID_STATUTE_ID",
                Assert.Throws<LawSourcesException>(() => LawHistory.Verify(sourceId, Response())).Code);
        }
    }

    [Fact]
    public void Completeness_remains_unverified_when_history_is_not_reported_partial()
    {
        JsonObject response = Response();
        response["article_history"]!.AsObject()["partial"] = false;
        Assert.Equal("SOURCE_HISTORY_COMPLETENESS_UNVERIFIED",
            Text(LawHistory.Verify("A0000001:3-1", response), "status"));
    }

    private static string Text(JsonNode node, string property) => node[property]!.GetValue<string>();
}
