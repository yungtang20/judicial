using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Judicial3.Legal.Sources;

/// <summary>
/// Indexes caller-supplied official article history. Promulgation dates are recorded as reported
/// dates only; they never become effective dates or event-date applicability.
/// </summary>
public static partial class LawHistory
{
    public const string ResponseOrigin = "CALLER_SUPPLIED_NOT_AUTHENTICATED";
    public const string NotVerified = "NOT_VERIFIED";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static JsonObject Verify(string sourceId, string responseJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(responseJson);
        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(responseJson);
        }
        catch (JsonException)
        {
            throw new LawSourcesException("INVALID_RESPONSE_DOCUMENT");
        }
        return Verify(sourceId, parsed);
    }

    public static JsonObject Verify(string sourceId, JsonNode? response)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        Match id = StatuteId().Match(sourceId);
        if (!id.Success)
            throw new LawSourcesException("INVALID_STATUTE_ID");
        string pcode = id.Groups[1].Value;
        string number = id.Groups[2].Value;

        var result = new JsonObject
        {
            ["source_id"] = sourceId,
            ["response_origin"] = ResponseOrigin,
            ["event_date_applicability"] = NotVerified,
            ["effective_dates"] = NotVerified,
            ["versions"] = new JsonArray()
        };

        if (response is not JsonObject document ||
            IsTruthy(document["error"]) ||
            !IsTrue(document["success"]))
        {
            result["status"] = "RETRIEVAL_FAILED";
            return result;
        }

        string? sourceUrl = StringValue(document["source_url"]);
        JsonObject? law = document["law"] as JsonObject;
        if (law is null || StringValue(law["pcode"]) != pcode ||
            !IsStatuteResponseUrl(sourceUrl, pcode, number))
        {
            result["status"] = "SOURCE_IDENTITY_MISMATCH";
            return result;
        }

        JsonObject? history = document["article_history"] as JsonObject;
        if (history is null || !IsTrue(history["available"]))
        {
            result["status"] = "HISTORY_UNAVAILABLE";
            return result;
        }

        string? historyUrl = StringValue(history["source_url"]);
        if (StringValue(history["article_no"]) != number ||
            !IsOfficialUrl(historyUrl, "law.moj.gov.tw", ["/lawclass/lawoldverlist.aspx"], "pcode", pcode))
        {
            result["status"] = "SOURCE_IDENTITY_MISMATCH";
            return result;
        }

        if (history["revisions"] is not JsonArray revisions || revisions.Count == 0 ||
            !TryLong(history["revision_count"], out long revisionCount) || revisionCount != revisions.Count)
        {
            result["status"] = "HISTORY_RECORDS_UNAVAILABLE_OR_INCONSISTENT";
            return result;
        }

        if (document["articles"] is not JsonArray articles)
        {
            result["status"] = "CURRENT_RECORD_UNAVAILABLE";
            return result;
        }

        string? current = null;
        int currentCount = 0;
        foreach (JsonNode? row in articles)
        {
            if (row is JsonObject record && StringValue(record["number"]) == number)
            {
                currentCount++;
                current = StringValue(record["content"]);
            }
        }
        if (currentCount != 1 || string.IsNullOrWhiteSpace(current))
        {
            result["status"] = "CURRENT_RECORD_UNAVAILABLE";
            return result;
        }

        string currentDigest = Hash(Compact(current));
        var versions = new SortedDictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (JsonNode? item in revisions)
        {
            if (item is not JsonObject version)
                throw new LawSourcesException("INVALID_HISTORICAL_VERSION");
            string? day = StringValue(version["lnndate"]);
            string? text = StringValue(version["content"]);
            if (day is null || !DayFormat().IsMatch(day) || string.IsNullOrWhiteSpace(text) ||
                versions.ContainsKey(day) ||
                !DateTime.TryParseExact(day, "yyyyMMdd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out _))
            {
                throw new LawSourcesException("INVALID_HISTORICAL_VERSION");
            }
            string compactDigest = Hash(Compact(text));
            versions[day] = new JsonObject
            {
                ["reported_promulgation_date"] = day,
                ["text_sha256"] = Hash(text),
                ["compact_text_sha256"] = compactDigest,
                ["matches_current_response_text"] = compactDigest == currentDigest
            };
        }

        bool partial = IsTrue(history["partial"]);
        bool latestMatches = versions.Values.Last()["matches_current_response_text"]!.GetValue<bool>();
        string status = !latestMatches
            ? "LATEST_HISTORY_TEXT_DIFFERS"
            : partial
                ? "SOURCE_REPORTED_PARTIAL_HISTORY"
                : "SOURCE_HISTORY_COMPLETENESS_UNVERIFIED";

        result["status"] = status;
        result["history_source_url"] = historyUrl;
        result["source_reports_partial_history"] = partial;
        var ordered = new JsonArray();
        foreach (JsonObject version in versions.Values)
            ordered.Add(version.DeepClone());
        result["versions"] = ordered;
        return result;
    }

    public static string ToJson(JsonObject result) => result.ToJsonString(JsonOptions);

    private static bool IsStatuteResponseUrl(string? url, string pcode, string number)
    {
        if (!TryParseUrl(url, out Uri? uri) ||
            !string.Equals(uri.Host, "law.moj.gov.tw", StringComparison.OrdinalIgnoreCase))
            return false;
        var query = ParseQuery(uri.Query);
        if (!query.TryGetValue("pcode", out string? values) || values != pcode)
            return false;
        string path = uri.AbsolutePath.ToLowerInvariant();
        if (path == "/lawclass/lawall.aspx")
            return true;
        return path == "/lawclass/lawsingle.aspx" &&
               query.TryGetValue("flno", out string? flno) && flno == number;
    }

    private static bool IsOfficialUrl(string? url, string host, string[] paths, string key, string value)
    {
        if (!TryParseUrl(url, out Uri? uri) ||
            !string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(uri.Host, host, StringComparison.OrdinalIgnoreCase) ||
            !paths.Contains(uri.AbsolutePath.ToLowerInvariant(), StringComparer.Ordinal))
            return false;
        var query = ParseQuery(uri.Query);
        return query.TryGetValue(key, out string? actual) && actual == value;
    }

    private static bool TryParseUrl(string? url, out Uri uri) =>
        Uri.TryCreate(url, UriKind.Absolute, out uri!) &&
        string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase);

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int separator = pair.IndexOf('=');
            string key = Uri.UnescapeDataString(separator < 0 ? pair : pair[..separator]);
            string value = separator < 0 ? "" : Uri.UnescapeDataString(pair[(separator + 1)..]);
            if (!result.TryAdd(key, value))
                result[key] = "\u0000DUPLICATE";
        }
        return result;
    }

    private static string? StringValue(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    private static bool IsTrue(JsonNode? node) => node is JsonValue value && value.TryGetValue(out bool flag) && flag;

    private static bool IsTruthy(JsonNode? node) => node switch
    {
        null => false,
        JsonValue value when value.TryGetValue(out bool flag) => flag,
        JsonValue value when value.TryGetValue(out string? text) => !string.IsNullOrEmpty(text),
        JsonArray array => array.Count > 0,
        JsonObject obj => obj.Count > 0,
        _ => false
    };

    private static bool TryLong(JsonNode? node, out long number)
    {
        number = 0;
        return node is JsonValue value &&
               long.TryParse(value.ToJsonString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
    }

    private static string Compact(string text) => string.Concat(text.Where(character => !char.IsWhiteSpace(character)));

    private static string Hash(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    [GeneratedRegex(@"^([A-Z][0-9]{7}):([0-9]+(?:-[0-9]+)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex StatuteId();

    [GeneratedRegex("^[0-9]{8}$", RegexOptions.CultureInvariant)]
    private static partial Regex DayFormat();
}
