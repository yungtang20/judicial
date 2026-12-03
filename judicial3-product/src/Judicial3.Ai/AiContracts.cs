using System.Text.Json;
using System.Text.Json.Serialization;

namespace Judicial3.Ai;

public class AiException : Exception
{
    public AiException(string message) : base(message) { }
}

public sealed class AiUnavailableException : AiException
{
    public int? HttpStatus { get; }
    public AiUnavailableException(string message, int? httpStatus = null) : base(message) => HttpStatus = httpStatus;
}

public sealed class AiResponseInvalidException : AiException
{
    public AiResponseInvalidException(string message) : base(message) { }
}

public sealed record AiResult(string DraftJson, string Model, string InputSha256, string OutputSha256, int? PromptTokens, int? CompletionTokens);

/// <summary>單一構成要件的涵攝結果（元素級分析，票 02）。</summary>
public sealed record CandidateElement(
    string Element,
    string Status,
    string Inference,
    string Support,
    string Against,
    IReadOnlyList<string> BasisQuotes,
    string? LegalArticleKey = null);

/// <summary>候選罪名：罪名＋整體 status＋逐要件涵攝。</summary>
public sealed record CandidateOffense(
    string Offense,
    string Status,
    string ReasonsFor,
    string ReasonsAgainst,
    IReadOnlyList<CandidateElement> Elements);

/// <summary>證據缺口：三分類（主觀證據／客觀跡證／程序查核）＋查什麼、怎麼查。</summary>
public sealed record EvidenceGap(string Category, string Text);

/// <summary>一次元素級分析的完整結構化結果（validate＋parse 後）。</summary>
public sealed record StructuredAnalysis(
    bool RequiresHumanReview,
    IReadOnlyList<CandidateOffense> Candidates,
    IReadOnlyList<EvidenceGap> Gaps,
    string RawJson);

public static class AnalysisContract
{
    /// <summary>要件涵攝狀態的合法值（與 Domain.ElementStatus 同字串，Ai 層不引用 Domain）。</summary>
    public static readonly IReadOnlySet<string> ElementStatuses =
        new HashSet<string>(StringComparer.Ordinal) { "Satisfied", "NotSatisfied", "Unknown", "Disputed" };

    /// <summary>推論標記的合法值（與 Domain.ElementInference 同字串）。</summary>
    public static readonly IReadOnlySet<string> ElementInferences =
        new HashSet<string>(StringComparer.Ordinal) { "ConfirmedFact", "AiInference", "SourceMissing" };

    /// <summary>證據缺口的合法分類（與 Domain.GapCategory 同字串）。</summary>
    public static readonly IReadOnlySet<string> GapCategories =
        new HashSet<string>(StringComparer.Ordinal) { "SubjectiveEvidence", "ObjectiveTrace", "ProcedureCheck" };

    /// <summary>
    /// 元素級分析契約（票 02）：候選罪名逐要件涵攝。
    /// 每一段引文必須是 <paramref name="sanitizedText"/> 的逐字子串（Ordinal）——捏造引文（含空引文）即整份拒收。
    /// ConfirmedFact 且非 Unknown 的要件必須附至少一筆引文；SourceMissing 要件不得附引文。
    /// </summary>
    public static void Validate(string draftJson, string sanitizedText)
    {
        JsonDocument document;
        try { document = JsonDocument.Parse(draftJson); }
        catch (JsonException) { throw new AiResponseInvalidException("Output is not valid JSON."); }
        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) throw new AiResponseInvalidException("Output root must be an object.");
            if (!root.TryGetProperty("requiresHumanReview", out var review) || review.ValueKind != JsonValueKind.True)
                throw new AiResponseInvalidException("requiresHumanReview must be true.");
            if (!root.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array)
                throw new AiResponseInvalidException("candidates must be an array.");
            int count = candidates.GetArrayLength();
            if (count < 1 || count > 4) throw new AiResponseInvalidException("candidates must contain 1 to 4 entries.");
            foreach (var candidate in candidates.EnumerateArray())
            {
                ReadCandidate(candidate, sanitizedText);
            }
            if (!root.TryGetProperty("evidenceGaps", out var gaps) || gaps.ValueKind != JsonValueKind.Array)
                throw new AiResponseInvalidException("evidenceGaps must be an array.");
            if (gaps.GetArrayLength() > 8) throw new AiResponseInvalidException("evidenceGaps must contain 0 to 8 entries.");
            foreach (var gap in gaps.EnumerateArray())
            {
                if (gap.ValueKind != JsonValueKind.Object)
                    throw new AiResponseInvalidException("Each evidenceGap must be an object {category, text}.");
                if (!gap.TryGetProperty("category", out var category) || category.ValueKind != JsonValueKind.String ||
                    !GapCategories.Contains(category.GetString() ?? ""))
                    throw new AiResponseInvalidException("evidenceGap category must be SubjectiveEvidence, ObjectiveTrace or ProcedureCheck.");
                if (!gap.TryGetProperty("text", out var text) || text.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(text.GetString()))
                    throw new AiResponseInvalidException("evidenceGap text must be a non-empty string.");
            }
        }
    }

    /// <summary>解析並驗證為結構化結果；契約不符拋 <see cref="AiResponseInvalidException"/>（呼叫端整批拒收）。</summary>
    public static StructuredAnalysis Parse(string draftJson, string sanitizedText)
    {
        Validate(draftJson, sanitizedText);
        using var document = JsonDocument.Parse(draftJson);
        var root = document.RootElement;
        var offenseList = new List<CandidateOffense>();
        foreach (var candidate in root.GetProperty("candidates").EnumerateArray())
            offenseList.Add(ReadCandidate(candidate, sanitizedText));
        var gaps = new List<EvidenceGap>();
        foreach (var gap in root.GetProperty("evidenceGaps").EnumerateArray())
            gaps.Add(new EvidenceGap(gap.GetProperty("category").GetString()!, gap.GetProperty("text").GetString()!.Trim()));
        return new StructuredAnalysis(true, offenseList.AsReadOnly(), gaps.AsReadOnly(), draftJson);
    }

    private static CandidateOffense ReadCandidate(JsonElement candidate, string sanitizedText)
    {
        if (candidate.ValueKind != JsonValueKind.Object)
            throw new AiResponseInvalidException("Each candidate must be an object.");
        if (!candidate.TryGetProperty("offense", out var offense) || offense.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(offense.GetString()))
            throw new AiResponseInvalidException("Each candidate needs a non-empty offense string.");
        if (!candidate.TryGetProperty("status", out var status) || status.ValueKind != JsonValueKind.String ||
            status.GetString() is not ("true" or "false" or "unknown"))
            throw new AiResponseInvalidException("status must be true, false or unknown.");
        string reasonsFor = candidate.TryGetProperty("reasonsFor", out var rf) && rf.ValueKind == JsonValueKind.String ? rf.GetString()! : "";
        string reasonsAgainst = candidate.TryGetProperty("reasonsAgainst", out var ra) && ra.ValueKind == JsonValueKind.String ? ra.GetString()! : "";

        if (!candidate.TryGetProperty("elements", out var elements) || elements.ValueKind != JsonValueKind.Array)
            throw new AiResponseInvalidException("Each candidate needs an elements array.");
        int elementCount = elements.GetArrayLength();
        if (elementCount < 1 || elementCount > 8)
            throw new AiResponseInvalidException("elements must contain 1 to 8 entries.");
        var parsedElements = new List<CandidateElement>(elementCount);
        foreach (var element in elements.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
                throw new AiResponseInvalidException("Each element must be an object.");
            if (!element.TryGetProperty("element", out var name) || name.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(name.GetString()))
                throw new AiResponseInvalidException("Each element needs a non-empty element name.");
            if (!element.TryGetProperty("status", out var eStatus) || eStatus.ValueKind != JsonValueKind.String ||
                !ElementStatuses.Contains(eStatus.GetString() ?? ""))
                throw new AiResponseInvalidException("element status must be Satisfied, NotSatisfied, Unknown or Disputed.");
            if (!element.TryGetProperty("inference", out var inference) || inference.ValueKind != JsonValueKind.String ||
                !ElementInferences.Contains(inference.GetString() ?? ""))
                throw new AiResponseInvalidException("element inference must be ConfirmedFact, AiInference or SourceMissing.");
            string support = element.TryGetProperty("support", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString()! : "";
            string against = element.TryGetProperty("against", out var a) && a.ValueKind == JsonValueKind.String ? a.GetString()! : "";
            string? legalArticleKey = ReadLegalArticleKey(element);
            if (!element.TryGetProperty("basisQuotes", out var quotes) || quotes.ValueKind != JsonValueKind.Array)
                throw new AiResponseInvalidException("element basisQuotes must be an array.");
            if (quotes.GetArrayLength() > 3)
                throw new AiResponseInvalidException("element basisQuotes must contain 0 to 3 entries.");
            var quoteList = new List<string>(quotes.GetArrayLength());
            foreach (var quote in quotes.EnumerateArray())
            {
                if (quote.ValueKind != JsonValueKind.String)
                    throw new AiResponseInvalidException("element basisQuotes must be strings.");
                string value = quote.GetString()!;
                if (value.Length == 0)
                    throw new AiResponseInvalidException("element basisQuote must not be empty.");
                if (!sanitizedText.Contains(value, StringComparison.Ordinal))
                    throw new AiResponseInvalidException("element basisQuote is not a verbatim substring of the sanitized input (possible fabrication).");
                quoteList.Add(value);
            }
            // 推論標記與引文的一致性：直接引自輸入（ConfirmedFact）且非 Unknown 要件必須附引文；
            // 輸入欠缺（SourceMissing）不得附引文。
            string inferenceValue = inference.GetString()!;
            string statusValue = eStatus.GetString()!;
            if (inferenceValue == "ConfirmedFact" && statusValue != "Unknown" && quoteList.Count == 0)
                throw new AiResponseInvalidException("ConfirmedFact element (non-Unknown) requires at least one basisQuote.");
            if (inferenceValue == "SourceMissing" && quoteList.Count > 0)
                throw new AiResponseInvalidException("SourceMissing element must not carry basisQuotes.");
            parsedElements.Add(new CandidateElement(name.GetString()!.Trim(), statusValue, inferenceValue, support, against, quoteList.AsReadOnly(), legalArticleKey));
        }
        return new CandidateOffense(offense.GetString()!.Trim(), status.GetString()!, reasonsFor, reasonsAgainst, parsedElements.AsReadOnly());
    }

    /// <summary>
    /// 選用欄位 <c>legalArticleKey</c>：缺省或 null 代表模型未主張條號；只要出現就必須是
    /// <c>法規#條號</c> 格式，非法格式整批拒收（避免模糊字串被誤當成可解析鍵）。
    /// 格式合法但 manifest 無此條文者，由呼叫端標未核驗，不在契約層拒收。
    /// </summary>
    private static string? ReadLegalArticleKey(JsonElement element)
    {
        if (!element.TryGetProperty("legalArticleKey", out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.String)
            throw new AiResponseInvalidException("element legalArticleKey must be a string.");
        string key = value.GetString()!.Trim();
        if (key.Length == 0)
            throw new AiResponseInvalidException("element legalArticleKey must not be empty.");
        if (!LegalSourceCatalog.IsWellFormedClaim(key))
            throw new AiResponseInvalidException("element legalArticleKey must use 法規#條號 format.");
        return key;
    }
}
