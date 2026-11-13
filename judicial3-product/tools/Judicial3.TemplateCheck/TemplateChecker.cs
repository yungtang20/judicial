using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;

namespace Judicial3.TemplateCheck;

public static class TemplateChecker
{
    public sealed record Result(int ExitCode, string Sha256, IReadOnlyList<string> Errors, IReadOnlyList<string> Tags);

    public static Result Check(string path, IReadOnlyList<string> requiredTags)
    {
        if (!File.Exists(path)) return new Result(1, "", ["template not found"], []);
        string hash;
        using (var input = File.OpenRead(path)) hash = Convert.ToHexString(SHA256.HashData(input));
        try
        {
            using var document = WordprocessingDocument.Open(path, false);
            var errors = new List<string>();
            var main = document.MainDocumentPart ?? throw new InvalidDataException("missing main document part");
            var doc = main.Document;
            if (doc is null) errors.Add("empty document body");
            errors.AddRange(new OpenXmlValidator().Validate(document).Take(10).Select(v => v.Description ?? "").Where(e => !string.IsNullOrWhiteSpace(e)));
            var tags = new List<string>();
            if (doc is not null)
                tags.AddRange(doc.Descendants<SdtElement>().Select(s => s.SdtProperties?.GetFirstChild<Tag>()?.Val?.Value).Where(v => v is not null)!);
            foreach (var tag in requiredTags)
            {
                int count = tags.Count(t => t == tag);
                if (count == 0) errors.Add($"missing required tag: {tag}");
                else if (count > 1) errors.Add($"duplicate required tag: {tag} ({count})");
            }
            foreach (var part in document.Parts)
                if (part.OpenXmlPart.ContentType.Contains("macro", StringComparison.OrdinalIgnoreCase))
                    errors.Add($"macro-enabled part: {part.OpenXmlPart.Uri}");
            bool hasExternal = main.HyperlinkRelationships.Any(r => r.IsExternal)
                || doc?.Descendants<Hyperlink>().Any(h => h.Id is not null && main.HyperlinkRelationships.FirstOrDefault(r => r.Id == h.Id)?.IsExternal == true) == true;
            if (hasExternal) errors.Add("external hyperlink present");
            return new Result(errors.Count > 0 ? 1 : 0, hash, errors, tags.OrderBy(t => t, StringComparer.Ordinal).ToArray());
        }
        catch (Exception ex)
        {
            return new Result(1, hash, [ex.GetType().Name + ": " + ex.Message], []);
        }
    }

    public static Result Check(string path, string documentType)
    {
        return Check(path, LoadRequiredTags(documentType));
    }

    private static IReadOnlyList<string> LoadRequiredTags(string documentType)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "required-tags.json");
            if (File.Exists(candidate))
            {
                var json = File.ReadAllText(candidate);
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty(documentType, out var tags))
                {
                    return tags.EnumerateArray().Select(t => t.GetString()!).Where(t => t is not null).ToList();
                }
                return Array.Empty<string>();
            }
            dir = dir.Parent;
        }
        return Array.Empty<string>();
    }
}
