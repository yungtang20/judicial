using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Judicial3.Privacy;

public class PseudonymizationException : Exception
{
    public PseudonymizationException(string message) : base(message) { }
}

public sealed class UnknownTokenException : PseudonymizationException
{
    public string Token { get; }
    public UnknownTokenException(string token) : base("Unknown, cross-case or tampered token; refusing to guess.") => Token = token;
}

public sealed record SensitiveSpan(int Start, int Length, string EntityId)
{
    public int End => Start + Length;
    public SensitiveSpan Validate(string text)
    {
        if (Start < 0 || Length <= 0 || End > text.Length)
            throw new PseudonymizationException("Sensitive span is out of range.");
        if (string.IsNullOrWhiteSpace(EntityId))
            throw new PseudonymizationException("Entity ID is required.");
        if ((Start > 0 && char.IsLowSurrogate(text[Start]) && char.IsHighSurrogate(text[Start - 1])) ||
            (End < text.Length && char.IsHighSurrogate(text[End - 1]) && char.IsLowSurrogate(text[End])))
            throw new PseudonymizationException("Sensitive span splits a Unicode surrogate pair.");
        return this;
    }
}

public sealed record TokenEntry(string EntityId, string Original, string Token);

/// <summary>
/// 本機專用的還原資料：案件識別與 token 對照。不得序列化進入對外請求；
/// 對外請求只帶 <see cref="SanitizedPayload"/>（假名化文字）。
/// </summary>
public sealed class PseudonymizationContext
{
    public PseudonymizationContext(Guid caseId, IReadOnlyDictionary<string, TokenEntry> tokens)
    {
        if (caseId == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        this.CaseId = caseId;
        ArgumentNullException.ThrowIfNull(tokens);
        this.Mapping = tokens.ToFrozenDictionary(StringComparer.Ordinal);
        this.MappingSha256 = ComputeMappingSha256(this.Mapping);
    }

    public Guid CaseId { get; }

    public IReadOnlyDictionary<string, TokenEntry> Mapping { get; }

    /// <summary>token→id 對照表的決定性 SHA-256（不含原文），供落地稽核；同對照表必同雜湊。</summary>
    public string MappingSha256 { get; }

    private static string ComputeMappingSha256(IReadOnlyDictionary<string, TokenEntry> mapping)
    {
        string canonical = System.Text.Json.JsonSerializer.Serialize(
            mapping.OrderBy(e => e.Key, StringComparer.Ordinal)
                .Select(e => new { e.Key, EntityId = e.Value.EntityId }));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
}

/// <summary>對外可送出的假名化載荷：只含假名化文字，不含原始個資、token 對照表或案件識別。</summary>
public sealed class SanitizedPayload
{
    internal SanitizedPayload() { }

    public required string Text { get; init; }
}

public sealed class Pseudonymizer
{
    private const string Prefix = "[P-";
    private const int TokenBodyChars = 26;
    private static readonly Regex TokenPattern = new(@"\[P-[A-Z2-7]{26}\]", RegexOptions.Compiled);
    private static readonly char[] Base32 = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".ToCharArray();
    private readonly Guid caseId;
    private readonly Dictionary<string, string> entityToToken = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TokenEntry> tokens = new(StringComparer.Ordinal);

    public Pseudonymizer(Guid caseId)
    {
        if (caseId == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        this.caseId = caseId;
    }

    public Guid CaseId => caseId;

    public SanitizedPayload Sanitize(string text, IReadOnlyList<SensitiveSpan> spans)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(spans);
        var ordered = spans.Select(s => s.Validate(text)).OrderBy(s => s.Start).ThenBy(s => s.End).ToArray();
        for (int i = 1; i < ordered.Length; i++)
            if (ordered[i].Start < ordered[i - 1].End)
                throw new PseudonymizationException("Sensitive spans overlap.");
        var originals = new Dictionary<string, SensitiveSpan>(StringComparer.Ordinal);
        foreach (var span in ordered)
        {
            var current = text.AsSpan(span.Start, span.Length);
            if (originals.TryGetValue(span.EntityId, out var previous) &&
                !current.SequenceEqual(text.AsSpan(previous.Start, previous.Length)))
                throw new PseudonymizationException("One entity has different original text; refusing an ambiguous restoration.");
            if (entityToToken.TryGetValue(span.EntityId, out var existingToken) &&
                !current.SequenceEqual(tokens[existingToken].Original.AsSpan()))
                throw new PseudonymizationException("One entity has different original text; refusing an ambiguous restoration.");
            originals.TryAdd(span.EntityId, span);
        }
        var seen = new Dictionary<(int, int), string>();
        var builder = new StringBuilder(text.Length + ordered.Length * 40);
        int cursor = 0;
        foreach (var span in ordered)
        {
            string original = text.Substring(span.Start, span.Length);
            if (seen.TryGetValue((span.Start, span.Length), out var existingEntity) && existingEntity != span.EntityId)
                throw new PseudonymizationException("The same text span is claimed by two different entities; refusing to merge people.");
            seen[(span.Start, span.Length)] = span.EntityId;
            if (!entityToToken.TryGetValue(span.EntityId, out var token))
            {
                token = NewToken();
                entityToToken[span.EntityId] = token;
                tokens[token] = new TokenEntry(span.EntityId, original, token);
            }
            builder.Append(text, cursor, span.Start - cursor);
            builder.Append(token);
            cursor = span.End;
        }
        builder.Append(text, cursor, text.Length - cursor);
        return new SanitizedPayload { Text = builder.ToString() };
    }

    /// <summary>建立本機還原資料（含本案 token 對照）；context 綁定本 case，跨 case 還原會被擋。</summary>
    public PseudonymizationContext BuildContext() =>
        new(caseId, tokens);


    public string Restore(string sanitizedText, PseudonymizationContext context)
    {
        ArgumentNullException.ThrowIfNull(sanitizedText);
        ArgumentNullException.ThrowIfNull(context);
        if (context.CaseId != caseId) throw new UnknownTokenException("(cross-case context)");
        return TokenPattern.Replace(sanitizedText, match =>
        {
            if (!context.Mapping.TryGetValue(match.Value, out var entry))
                throw new UnknownTokenException(match.Value);
            return entry.Original;
        });
    }

    public string ExportMapping()
    {
        return JsonSerializer.Serialize(new { caseId, tokens = tokens.Values.Select(t => new { t.Token, t.EntityId, t.Original }) });
    }

    private string NewToken()
    {
        Span<byte> bytes = stackalloc byte[16];
        string token;
        do
        {
            RandomNumberGenerator.Fill(bytes);
            var chars = new StringBuilder(Prefix.Length + TokenBodyChars + 1);
            chars.Append(Prefix);
            for (int i = 0; i < TokenBodyChars; i++)
                chars.Append(Base32[bytes[i % bytes.Length] % 32]);
            chars.Append(']');
            token = chars.ToString();
        } while (tokens.ContainsKey(token));
        return token;
    }
}
