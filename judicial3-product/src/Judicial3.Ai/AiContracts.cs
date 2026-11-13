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

public sealed record CandidateOffense(string Offense, string Status, string[] BasisQuotes, string ReasonsFor, string ReasonsAgainst);

public sealed record AnalysisDraft(string[] CandidatesJson, string[] EvidenceGaps, bool RequiresHumanReview, string RawJson);

public sealed record AiResult(string DraftJson, string Model, string InputSha256, string OutputSha256, int? PromptTokens, int? CompletionTokens);

public static class AnalysisContract
{
    public static void Validate(string draftJson, string sanitizedText)
    {
        JsonDocument document;
        try { document = JsonDocument.Parse(draftJson); }
        catch (JsonException ex) { throw new AiResponseInvalidException("Output is not valid JSON: " + ex.Message); }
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
                if (!candidate.TryGetProperty("offense", out var offense) || offense.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(offense.GetString()))
                    throw new AiResponseInvalidException("Each candidate needs a non-empty offense string.");
                if (!candidate.TryGetProperty("status", out var status) || status.ValueKind != JsonValueKind.String ||
                    status.GetString() is not ("true" or "false" or "unknown"))
                    throw new AiResponseInvalidException("status must be true, false or unknown.");
                if (!candidate.TryGetProperty("basisQuotes", out var quotes) || quotes.ValueKind != JsonValueKind.Array)
                    throw new AiResponseInvalidException("basisQuotes must be an array.");
                foreach (var quote in quotes.EnumerateArray())
                {
                    if (quote.ValueKind != JsonValueKind.String) throw new AiResponseInvalidException("basisQuotes must be strings.");
                    string value = quote.GetString()!;
                    if (value.Length == 0) throw new AiResponseInvalidException("basisQuotes must not be empty.");
                    if (!sanitizedText.Contains(value, StringComparison.Ordinal))
                        throw new AiResponseInvalidException("basisQuote is not a verbatim substring of the sanitized input (possible fabrication).");
                }
            }
        }
    }
}
