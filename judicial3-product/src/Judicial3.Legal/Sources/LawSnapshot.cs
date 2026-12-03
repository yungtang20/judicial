using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace Judicial3.Legal.Sources;

public sealed record SnapshotFeed(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("url")] string Url,
    [property: JsonPropertyName("published")] string Published,
    [property: JsonPropertyName("imported_utc")] string ImportedUtc,
    [property: JsonPropertyName("zip_sha256")] string ZipSha256,
    [property: JsonPropertyName("law_count")] long LawCount,
    [property: JsonPropertyName("article_count")] long ArticleCount);

public sealed record SnapshotImportResult(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("imported_utc")] string ImportedUtc,
    [property: JsonPropertyName("feeds")] IReadOnlyList<SnapshotFeed> Feeds);

public sealed record SnapshotArticle(
    [property: JsonPropertyName("number")] string Number,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("content")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Content,
    [property: JsonPropertyName("text_sha256")] string TextSha256);

public sealed record SnapshotLookupResult(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("pcode")] string Pcode,
    [property: JsonPropertyName("law")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    JsonElement? Law,
    [property: JsonPropertyName("articles")] IReadOnlyList<SnapshotArticle> Articles,
    [property: JsonPropertyName("feed")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    SnapshotFeed? Feed,
    [property: JsonPropertyName("effect_status")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? EffectStatus,
    [property: JsonPropertyName("effect_indicators")] IReadOnlyList<string> EffectIndicators,
    [property: JsonPropertyName("event_date_applicability")] string EventDateApplicability);

public sealed record MetadataValueChange(
    [property: JsonPropertyName("before")] string? Before,
    [property: JsonPropertyName("after")] string? After);

public sealed record SnapshotLawChange(
    [property: JsonPropertyName("pcode")] string Pcode,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("old_sha256")] string? OldSha256,
    [property: JsonPropertyName("new_sha256")] string? NewSha256,
    [property: JsonPropertyName("metadata_changed_fields")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? MetadataChangedFields = null,
    [property: JsonPropertyName("effect_metadata_changes")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyDictionary<string, MetadataValueChange>? EffectMetadataChanges = null);

public sealed record SnapshotArticleChange(
    [property: JsonPropertyName("pcode")] string Pcode,
    [property: JsonPropertyName("number")] string Number,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("old_sha256")] string? OldSha256,
    [property: JsonPropertyName("new_sha256")] string? NewSha256);

public sealed record SnapshotDiffFeeds(
    [property: JsonPropertyName("before")] IReadOnlyList<SnapshotFeed> Before,
    [property: JsonPropertyName("after")] IReadOnlyList<SnapshotFeed> After);

public sealed record SnapshotDiff(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("feeds")] SnapshotDiffFeeds Feeds,
    [property: JsonPropertyName("laws")] IReadOnlyList<SnapshotLawChange> Laws,
    [property: JsonPropertyName("articles")] IReadOnlyList<SnapshotArticleChange> Articles);

/// <summary>
/// Immutable local import of the official 全國法規資料庫 law/order feeds. The snapshot
/// records reported text and hashes only; it never asserts applicability or legal effect.
/// </summary>
public static class LawSnapshot
{
    private const string Schema = """
        CREATE TABLE feed(kind TEXT PRIMARY KEY, url TEXT NOT NULL, published TEXT NOT NULL,
                          imported_utc TEXT NOT NULL, zip_sha256 TEXT NOT NULL,
                          law_count INTEGER NOT NULL, article_count INTEGER NOT NULL) WITHOUT ROWID;
        CREATE TABLE law(pcode TEXT PRIMARY KEY, kind TEXT NOT NULL REFERENCES feed(kind),
                         name TEXT NOT NULL, metadata TEXT NOT NULL, metadata_sha256 TEXT NOT NULL) WITHOUT ROWID;
        CREATE TABLE article(pcode TEXT NOT NULL REFERENCES law(pcode), number TEXT NOT NULL,
                             label TEXT NOT NULL, position INTEGER NOT NULL,
                             content TEXT NOT NULL, text_sha256 TEXT NOT NULL,
                             PRIMARY KEY(pcode, number)) WITHOUT ROWID;
        """;

    private static readonly Regex PublicationStamp = new(
        @"^[0-9]{4}/[0-9]{2}/[0-9]{2}(?: (?:上午|下午) [0-9]{1,2}:[0-9]{2}:[0-9]{2})?$",
        RegexOptions.CultureInvariant);

    private static readonly Regex ArticleNumberPattern = new(
        @"^(?:第)?([0-9]+)(?:[-之]([0-9]+))?(?:條)?(?:之([0-9]+))?$",
        RegexOptions.CultureInvariant);

    private static readonly Regex PcodePattern = new(@"^[A-Z][0-9]{7}$", RegexOptions.CultureInvariant);

    private static readonly Regex EightDigits = new(@"^[0-9]{8}$", RegexOptions.CultureInvariant);

    private static readonly string[] EffectMetadataFields =
    {
        "LawModifiedDate", "LawEffectiveDate", "LawEffectiveNote", "LawAbandonNote", "LawCategory"
    };

    private sealed record ArticleData(string Pcode, string Number, string Label, int Position, string Content);

    private sealed record LawData(
        string Pcode,
        string Kind,
        string Name,
        string MetadataJson,
        string MetadataSha256,
        IReadOnlyList<ArticleData> Articles,
        IReadOnlyDictionary<string, JsonElement> Metadata);

    private sealed record FeedData(
        LawDataset Dataset,
        string Published,
        string ZipSha256,
        IReadOnlyList<LawData> Laws,
        long ArticleCount);

    public static SnapshotImportResult Import(string lawZip, string orderZip, string outputPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lawZip);
        ArgumentException.ThrowIfNullOrWhiteSpace(orderZip);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        string imported = DateTimeOffset.UtcNow.ToString(
            "yyyy-MM-dd'T'HH:mm:ss.ffffff'+00:00'", CultureInfo.InvariantCulture);
        var feeds = new List<FeedData>
        {
            LoadFeed(LawDatasets.Law, lawZip),
            LoadFeed(LawDatasets.Order, orderZip)
        };
        if (feeds.Select(feed => feed.Published).Distinct(StringComparer.Ordinal).Count() != 1)
            throw new LawSourcesException("DATASET_PUBLICATION_MISMATCH");

        string full = Path.GetFullPath(outputPath);
        using (new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
        }

        try
        {
            WriteSnapshot(full, feeds, imported);
        }
        catch
        {
            File.Delete(full);
            throw;
        }

        return new SnapshotImportResult(
            LawSourcesContract.ImportedStatus,
            imported,
            feeds.Select(feed => ToFeedRecord(feed, imported)).ToList());
    }

    public static SnapshotLookupResult Lookup(string snapshotPath, string pcode, string? article = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshotPath);
        string canonical = NormalizePcode(pcode);
        using SqliteConnection db = OpenReadOnly(snapshotPath);
        using SqliteCommand lawCommand = db.CreateCommand();
        lawCommand.CommandText = "SELECT kind, name, metadata FROM law WHERE pcode = $pcode";
        lawCommand.Parameters.AddWithValue("$pcode", canonical);
        string? kind;
        JsonElement metadata;
        using (SqliteDataReader reader = lawCommand.ExecuteReader())
        {
            if (!reader.Read())
                return new SnapshotLookupResult("LAW_NOT_FOUND", canonical, null,
                    Array.Empty<SnapshotArticle>(), null, null, Array.Empty<string>(),
                    LawSourcesContract.EventDateApplicability);

            kind = reader.GetString(0);
            using JsonDocument document = JsonDocument.Parse(reader.GetString(2));
            metadata = document.RootElement.Clone();
        }

        var articles = new List<SnapshotArticle>();
        using (SqliteCommand articleCommand = db.CreateCommand())
        {
            if (article is null)
            {
                articleCommand.CommandText =
                    "SELECT number, label, text_sha256 FROM article WHERE pcode = $pcode ORDER BY position";
                articleCommand.Parameters.AddWithValue("$pcode", canonical);
            }
            else
            {
                articleCommand.CommandText =
                    "SELECT number, label, content, text_sha256 FROM article WHERE pcode = $pcode AND number = $number";
                articleCommand.Parameters.AddWithValue("$pcode", canonical);
                articleCommand.Parameters.AddWithValue("$number", NormalizeArticleNumber(article));
            }

            using SqliteDataReader reader = articleCommand.ExecuteReader();
            while (reader.Read())
            {
                articles.Add(article is null
                    ? new SnapshotArticle(reader.GetString(0), reader.GetString(1), null, reader.GetString(2))
                    : new SnapshotArticle(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
            }
        }

        SnapshotFeed feed = ReadFeed(db, kind!);
        string? abandonNote = ReadString(metadata, "LawAbandonNote");
        return new SnapshotLookupResult(
            articles.Count > 0 ? "SNAPSHOT_RECORD" : "ARTICLE_NOT_FOUND",
            canonical,
            metadata,
            articles,
            feed,
            string.IsNullOrEmpty(abandonNote) ? "NOT_VERIFIED" : "ABANDONMENT_MARKER_PRESENT",
            EffectIndicators(metadata, feed.ImportedUtc),
            LawSourcesContract.EventDateApplicability);
    }

    public static IReadOnlyDictionary<string, string> FeedDigests(string snapshotPath)
    {
        using SqliteConnection db = OpenReadOnly(snapshotPath);
        using SqliteCommand command = db.CreateCommand();
        command.CommandText = "SELECT kind, zip_sha256 FROM feed";
        var digests = new Dictionary<string, string>(StringComparer.Ordinal);
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
            digests[reader.GetString(0)] = reader.GetString(1);
        return digests;
    }

    public static SnapshotDiff Diff(string beforePath, string afterPath, string? pcode = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(beforePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(afterPath);
        string? filter = string.IsNullOrWhiteSpace(pcode) ? null : pcode.Trim().ToUpperInvariant();

        SnapshotState before = ReadState(beforePath);
        SnapshotState after = ReadState(afterPath);

        var laws = new List<SnapshotLawChange>();
        foreach (string code in before.Laws.Keys.Union(after.Laws.Keys).OrderBy(key => key, StringComparer.Ordinal))
        {
            if (filter is not null && !string.Equals(code, filter, StringComparison.Ordinal))
                continue;
            before.Laws.TryGetValue(code, out LawRow? oldRow);
            after.Laws.TryGetValue(code, out LawRow? newRow);
            if (oldRow is null)
            {
                laws.Add(new SnapshotLawChange(code, "ADDED", null, newRow!.MetadataSha256));
            }
            else if (newRow is null)
            {
                laws.Add(new SnapshotLawChange(code, "REMOVED", oldRow.MetadataSha256, null));
            }
            else if (!string.Equals(oldRow.MetadataSha256, newRow.MetadataSha256, StringComparison.Ordinal))
            {
                List<string> fields = ChangedFields(oldRow.Metadata, newRow.Metadata);
                laws.Add(new SnapshotLawChange(code, "CHANGED", oldRow.MetadataSha256, newRow.MetadataSha256,
                    fields, EffectChanges(oldRow.Metadata, newRow.Metadata, fields)));
            }
        }

        var articles = new List<SnapshotArticleChange>();
        foreach ((string code, string number) in before.Articles.Keys.Union(after.Articles.Keys)
                     .OrderBy(key => key.Pcode, StringComparer.Ordinal)
                     .ThenBy(key => key.Number, StringComparer.Ordinal))
        {
            if (filter is not null && !string.Equals(code, filter, StringComparison.Ordinal))
                continue;
            before.Articles.TryGetValue((code, number), out string? oldSha);
            after.Articles.TryGetValue((code, number), out string? newSha);
            string status;
            if (oldSha is null)
                status = "ADDED";
            else if (newSha is null)
                status = "REMOVED";
            else if (!string.Equals(oldSha, newSha, StringComparison.Ordinal))
                status = "CHANGED";
            else
                continue;
            articles.Add(new SnapshotArticleChange(code, number, status, oldSha, newSha));
        }

        return new SnapshotDiff(
            LawSourcesContract.DiffStatus,
            new SnapshotDiffFeeds(before.Feeds, after.Feeds),
            laws,
            articles);
    }

    public static string NormalizeArticleNumber(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var builder = new StringBuilder(value.Length);
        foreach (char character in value)
        {
            if (!char.IsWhiteSpace(character))
                builder.Append(character);
        }

        Match match = ArticleNumberPattern.Match(builder.ToString());
        if (!match.Success || (match.Groups[2].Success && match.Groups[3].Success))
            throw new LawSourcesException("INVALID_ARTICLE_NUMBER", value);
        string suffix = match.Groups[2].Success ? match.Groups[2].Value : match.Groups[3].Value;
        string major = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
        return string.IsNullOrEmpty(suffix)
            ? major
            : major + "-" + int.Parse(suffix, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
    }

    private sealed record LawRow(string MetadataSha256, IReadOnlyDictionary<string, JsonElement> Metadata);

    private sealed record SnapshotState(
        IReadOnlyList<SnapshotFeed> Feeds,
        IReadOnlyDictionary<string, LawRow> Laws,
        IReadOnlyDictionary<(string Pcode, string Number), string> Articles);

    private static SnapshotState ReadState(string path)
    {
        using SqliteConnection db = OpenReadOnly(path);
        var feeds = new List<SnapshotFeed>();
        using (SqliteCommand command = db.CreateCommand())
        {
            command.CommandText =
                "SELECT kind, url, published, imported_utc, zip_sha256, law_count, article_count FROM feed ORDER BY kind";
            using SqliteDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                feeds.Add(new SnapshotFeed(reader.GetString(0), reader.GetString(1), reader.GetString(2),
                    reader.GetString(3), reader.GetString(4), reader.GetInt64(5), reader.GetInt64(6)));
            }
        }

        var laws = new Dictionary<string, LawRow>(StringComparer.Ordinal);
        using (SqliteCommand command = db.CreateCommand())
        {
            command.CommandText = "SELECT pcode, metadata, metadata_sha256 FROM law";
            using SqliteDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                using JsonDocument document = JsonDocument.Parse(reader.GetString(1));
                var map = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                foreach (JsonProperty property in document.RootElement.EnumerateObject())
                    map[property.Name] = property.Value.Clone();
                laws[reader.GetString(0)] = new LawRow(reader.GetString(2), map);
            }
        }

        var articles = new Dictionary<(string, string), string>();
        using (SqliteCommand command = db.CreateCommand())
        {
            command.CommandText = "SELECT pcode, number, text_sha256 FROM article";
            using SqliteDataReader reader = command.ExecuteReader();
            while (reader.Read())
                articles[(reader.GetString(0), reader.GetString(1))] = reader.GetString(2);
        }

        return new SnapshotState(feeds, laws, articles);
    }

    private static SqliteConnection OpenReadOnly(string path)
    {
        string full = Path.GetFullPath(path);
        if (!File.Exists(full))
            throw new FileNotFoundException("Law snapshot not found.", full);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = full,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        try
        {
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT kind FROM feed WHERE law_count > 0 AND article_count > 0";
            var kinds = new HashSet<string>(StringComparer.Ordinal);
            using (SqliteDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                    kinds.Add(reader.GetString(0));
            }

            if (!kinds.SetEquals(new[] { "law", "order" }))
                throw new LawSourcesException("SNAPSHOT_INCOMPLETE");
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static SnapshotFeed ReadFeed(SqliteConnection db, string kind)
    {
        using SqliteCommand command = db.CreateCommand();
        command.CommandText =
            "SELECT kind, url, published, imported_utc, zip_sha256, law_count, article_count FROM feed WHERE kind = $kind";
        command.Parameters.AddWithValue("$kind", kind);
        using SqliteDataReader reader = command.ExecuteReader();
        if (!reader.Read())
            throw new LawSourcesException("SNAPSHOT_INCOMPLETE");
        return new SnapshotFeed(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
            reader.GetString(4), reader.GetInt64(5), reader.GetInt64(6));
    }

    private static FeedData LoadFeed(LawDataset dataset, string path)
    {
        string full = Path.GetFullPath(path);
        var info = new FileInfo(full);
        if (!info.Exists)
            throw new FileNotFoundException("Official feed ZIP not found.", full);
        if (info.Length > LawSourcesContract.MaxFeedZipBytes)
            throw new LawSourcesException("DATASET_ZIP_TOO_LARGE");

        string digest = Sha256File(full);
        byte[] raw = ReadZipMember(full, dataset.Member);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(raw);
        }
        catch (JsonException error)
        {
            throw new LawSourcesException("DATASET_JSON_INVALID", error.Message);
        }

        using (document)
        {
            EnsureNoDuplicateKeys(document.RootElement);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("UpdateDate", out JsonElement updateDate)
                || updateDate.ValueKind != JsonValueKind.String
                || !root.TryGetProperty("Laws", out JsonElement lawsElement)
                || lawsElement.ValueKind != JsonValueKind.Array
                || lawsElement.GetArrayLength() == 0)
                throw new LawSourcesException("DATASET_SHAPE_INVALID");

            string published = updateDate.GetString()!;
            if (!PublicationStamp.IsMatch(published)
                || !DateTime.TryParseExact(published[..10], "yyyy/MM/dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out _))
                throw new LawSourcesException("DATASET_PUBLICATION_DATE_INVALID");

            var laws = new List<LawData>();
            long articleCount = 0;
            var seenNumbers = new HashSet<(string, string)>();
            foreach (JsonElement row in lawsElement.EnumerateArray())
            {
                LawData law = ReadLaw(row, dataset);
                foreach (ArticleData article in law.Articles)
                {
                    if (!seenNumbers.Add((article.Pcode, article.Number)))
                        throw new LawSourcesException("DATASET_ARTICLE_DUPLICATE",
                            article.Pcode + ":" + article.Number);
                }

                articleCount += law.Articles.Count;
                laws.Add(law);
            }

            return new FeedData(dataset, published, digest, laws, articleCount);
        }
    }

    private static byte[] ReadZipMember(string path, string member)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        ZipArchive archive;
        try
        {
            archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);
        }
        catch (InvalidDataException error)
        {
            throw new LawSourcesException("DATASET_ZIP_INVALID", error.Message);
        }

        using (archive)
        {
            List<ZipArchiveEntry> matches = archive.Entries
                .Where(entry => string.Equals(entry.FullName, member, StringComparison.Ordinal))
                .ToList();
            if (matches.Count != 1 || matches[0].Length > LawSourcesContract.MaxMemberBytes)
                throw new LawSourcesException("DATASET_MEMBER_INVALID", member);

            using Stream entryStream = matches[0].Open();
            using var buffer = new MemoryStream();
            var block = new byte[1024 * 1024];
            int read;
            while ((read = entryStream.Read(block, 0, block.Length)) > 0)
            {
                buffer.Write(block, 0, read);
                if (buffer.Length > LawSourcesContract.MaxMemberBytes)
                    throw new LawSourcesException("DATASET_MEMBER_TOO_LARGE");
            }

            return buffer.ToArray();
        }
    }

    private static void EnsureNoDuplicateKeys(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    if (!names.Add(property.Name))
                        throw new LawSourcesException("DATASET_DUPLICATE_JSON_KEY", property.Name);
                    EnsureNoDuplicateKeys(property.Value);
                }

                break;
            case JsonValueKind.Array:
                foreach (JsonElement item in element.EnumerateArray())
                    EnsureNoDuplicateKeys(item);
                break;
        }
    }

    private static LawData ReadLaw(JsonElement row, LawDataset dataset)
    {
        if (row.ValueKind != JsonValueKind.Object)
            throw new LawSourcesException("DATASET_LAW_INVALID");

        string[] required =
        {
            "LawLevel", "LawName", "LawURL", "LawCategory", "LawModifiedDate",
            "LawEffectiveDate", "LawEffectiveNote", "LawAbandonNote"
        };
        foreach (string key in required)
        {
            if (!row.TryGetProperty(key, out JsonElement value) || value.ValueKind != JsonValueKind.String)
                throw new LawSourcesException("DATASET_LAW_INVALID", key);
        }

        string level = row.GetProperty("LawLevel").GetString()!;
        string name = row.GetProperty("LawName").GetString()!;
        if (!dataset.Levels.Contains(level, StringComparer.Ordinal) || string.IsNullOrWhiteSpace(name))
            throw new LawSourcesException("DATASET_LAW_INVALID", level);

        if (!row.TryGetProperty("LawArticles", out JsonElement articlesElement)
            || articlesElement.ValueKind != JsonValueKind.Array
            || articlesElement.GetArrayLength() == 0)
            throw new LawSourcesException("DATASET_LAW_INVALID", "LawArticles");

        string pcode = ParsePcode(row.GetProperty("LawURL").GetString()!);
        var metadata = new SortedDictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (JsonProperty property in row.EnumerateObject())
        {
            if (property.Name is not ("LawArticles" or "sections"))
                metadata[property.Name] = property.Value.Clone();
        }

        var sections = new List<(int Position, string Label, string Text)>();
        var articles = new List<ArticleData>();
        int position = 0;
        foreach (JsonElement article in articlesElement.EnumerateArray())
        {
            if (article.ValueKind != JsonValueKind.Object
                || !article.TryGetProperty("ArticleType", out JsonElement type)
                || type.ValueKind != JsonValueKind.String
                || type.GetString() is not ("A" or "C")
                || !article.TryGetProperty("ArticleNo", out JsonElement number)
                || number.ValueKind != JsonValueKind.String
                || !article.TryGetProperty("ArticleContent", out JsonElement content)
                || content.ValueKind != JsonValueKind.String)
                throw new LawSourcesException("DATASET_ARTICLE_INVALID");

            string label = number.GetString()!;
            string text = content.GetString()!;
            if (type.GetString() == "C")
                sections.Add((position, label, text));
            else
                articles.Add(new ArticleData(pcode, NormalizeArticleNumber(label), label, position, text));
            position++;
        }

        if (articles.Count == 0)
            throw new LawSourcesException("DATASET_LAW_WITHOUT_NUMBERED_ARTICLES", pcode);

        metadata["sections"] = SectionsJson(sections);
        string metadataJson = CanonicalMetadata(metadata);
        return new LawData(pcode, dataset.Member == LawDatasets.Law.Member ? "law" : "order", name,
            metadataJson, Sha256Text(metadataJson), articles, metadata);
    }

    private static JsonElement SectionsJson(IReadOnlyList<(int Position, string Label, string Text)> sections)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions
               {
                   Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                   Indented = false
               }))
        {
            writer.WriteStartArray();
            foreach ((int position, string label, string text) in sections)
            {
                writer.WriteStartObject();
                writer.WriteString("label", label);
                writer.WriteNumber("position", position);
                writer.WriteString("text", text);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        using JsonDocument document = JsonDocument.Parse(buffer.ToArray());
        return document.RootElement.Clone();
    }

    private static string CanonicalMetadata(IReadOnlyDictionary<string, JsonElement> metadata)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions
               {
                   Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                   Indented = false
               }))
        {
            writer.WriteStartObject();
            foreach (KeyValuePair<string, JsonElement> entry in metadata)
            {
                writer.WritePropertyName(entry.Key);
                entry.Value.WriteTo(writer);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static string ParsePcode(string url)
    {
        string scheme = string.Empty;
        string netloc = string.Empty;
        string path = string.Empty;
        string query = string.Empty;
        Match match = Regex.Match(url,
            @"^(?<scheme>[A-Za-z][A-Za-z0-9+.-]*)://(?<netloc>[^/?#]*)(?<path>[^?#]*)(?:\?(?<query>[^#]*))?(?:#.*)?$",
            RegexOptions.CultureInvariant);
        if (match.Success)
        {
            scheme = match.Groups["scheme"].Value.ToLowerInvariant();
            netloc = match.Groups["netloc"].Value.ToLowerInvariant();
            path = match.Groups["path"].Value.ToLowerInvariant();
            query = match.Groups["query"].Value;
        }

        var values = new List<string>();
        foreach (string pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int equals = pair.IndexOf('=');
            string key = equals < 0 ? pair : pair[..equals];
            string value = equals < 0 ? string.Empty : pair[(equals + 1)..];
            key = Uri.UnescapeDataString(key.Replace('+', ' '));
            value = Uri.UnescapeDataString(value.Replace('+', ' '));
            if (key == "pcode" && value.Length > 0)
                values.Add(value);
        }

        if (scheme != "https" || netloc != "law.moj.gov.tw" || path != "/lawclass/lawall.aspx"
            || values.Count != 1 || !PcodePattern.IsMatch(values[0]))
            throw new LawSourcesException("INVALID_OFFICIAL_LAW_URL", url);
        return values[0];
    }

    private static void WriteSnapshot(string path, IReadOnlyList<FeedData> feeds, string imported)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString());
        connection.Open();
        using (SqliteCommand pragma = connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA foreign_keys = ON";
            pragma.ExecuteNonQuery();
            pragma.CommandText = Schema;
            pragma.ExecuteNonQuery();
        }

        using SqliteTransaction transaction = connection.BeginTransaction();
        foreach (FeedData feed in feeds)
        {
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText =
                    "INSERT INTO feed VALUES ($kind, $url, $published, $imported, $digest, $laws, $articles)";
                command.Parameters.AddWithValue("$kind", KindOf(feed.Dataset));
                command.Parameters.AddWithValue("$url", feed.Dataset.Url);
                command.Parameters.AddWithValue("$published", feed.Published);
                command.Parameters.AddWithValue("$imported", imported);
                command.Parameters.AddWithValue("$digest", feed.ZipSha256);
                command.Parameters.AddWithValue("$laws", feed.Laws.Count);
                command.Parameters.AddWithValue("$articles", feed.ArticleCount);
                command.ExecuteNonQuery();
            }

            foreach (LawData law in feed.Laws)
            {
                using SqliteCommand command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = "INSERT INTO law VALUES ($pcode, $kind, $name, $metadata, $sha)";
                command.Parameters.AddWithValue("$pcode", law.Pcode);
                command.Parameters.AddWithValue("$kind", law.Kind);
                command.Parameters.AddWithValue("$name", law.Name);
                command.Parameters.AddWithValue("$metadata", law.MetadataJson);
                command.Parameters.AddWithValue("$sha", law.MetadataSha256);
                command.ExecuteNonQuery();

                foreach (ArticleData article in law.Articles)
                {
                    using SqliteCommand insert = connection.CreateCommand();
                    insert.Transaction = transaction;
                    insert.CommandText =
                        "INSERT INTO article VALUES ($pcode, $number, $label, $position, $content, $sha)";
                    insert.Parameters.AddWithValue("$pcode", article.Pcode);
                    insert.Parameters.AddWithValue("$number", article.Number);
                    insert.Parameters.AddWithValue("$label", article.Label);
                    insert.Parameters.AddWithValue("$position", article.Position);
                    insert.Parameters.AddWithValue("$content", article.Content);
                    insert.Parameters.AddWithValue("$sha", Sha256Text(article.Content));
                    insert.ExecuteNonQuery();
                }
            }
        }

        transaction.Commit();
    }

    private static string KindOf(LawDataset dataset) => dataset.Member == LawDatasets.Law.Member ? "law" : "order";

    private static SnapshotFeed ToFeedRecord(FeedData feed, string imported) => new(
        KindOf(feed.Dataset), feed.Dataset.Url, feed.Published,
        imported, feed.ZipSha256, feed.Laws.Count, feed.ArticleCount);

    private static List<string> ChangedFields(
        IReadOnlyDictionary<string, JsonElement> previous,
        IReadOnlyDictionary<string, JsonElement> updated)
    {
        var fields = new List<string>();
        foreach (string key in previous.Keys.Union(updated.Keys).OrderBy(key => key, StringComparer.Ordinal))
        {
            bool inPrevious = previous.TryGetValue(key, out JsonElement oldValue);
            bool inUpdated = updated.TryGetValue(key, out JsonElement newValue);
            if (inPrevious != inUpdated || !JsonElement.DeepEquals(oldValue, newValue))
                fields.Add(key);
        }

        return fields;
    }

    private static IReadOnlyDictionary<string, MetadataValueChange> EffectChanges(
        IReadOnlyDictionary<string, JsonElement> previous,
        IReadOnlyDictionary<string, JsonElement> updated,
        IReadOnlyList<string> changedFields)
    {
        var changes = new Dictionary<string, MetadataValueChange>(StringComparer.Ordinal);
        foreach (string key in EffectMetadataFields)
        {
            if (!changedFields.Contains(key, StringComparer.Ordinal))
                continue;
            changes[key] = new MetadataValueChange(
                previous.TryGetValue(key, out JsonElement before) ? StringOf(before) : null,
                updated.TryGetValue(key, out JsonElement after) ? StringOf(after) : null);
        }

        return changes;
    }

    private static IReadOnlyList<string> EffectIndicators(JsonElement metadata, string importedUtc)
    {
        var indicators = new List<string>();
        string abandon = ReadString(metadata, "LawAbandonNote") ?? string.Empty;
        string category = ReadString(metadata, "LawCategory") ?? string.Empty;
        string effectiveNote = ReadString(metadata, "LawEffectiveNote") ?? string.Empty;
        string effective = ReadString(metadata, "LawEffectiveDate") ?? string.Empty;

        if (abandon.Length > 0)
            indicators.Add("ABANDONMENT_MARKER_PRESENT");
        if (category.Contains("停止適用", StringComparison.Ordinal))
            indicators.Add("NON_APPLICABILITY_CATEGORY_NOTE");
        if (effectiveNote.Length > 0)
            indicators.Add("EFFECTIVE_NOTE_REQUIRES_REVIEW");

        if (effective == "99991231")
        {
            indicators.Add("UNSPECIFIED_EFFECTIVE_DATE_MARKER");
        }
        else if (effective.Length > 0)
        {
            if (!EightDigits.IsMatch(effective)
                || !DateTime.TryParseExact(effective, "yyyyMMdd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTime recorded))
            {
                indicators.Add("EFFECTIVE_DATE_FORMAT_UNVERIFIED");
            }
            else
            {
                DateTimeOffset imported = DateTimeOffset.Parse(importedUtc, CultureInfo.InvariantCulture);
                DateTime localDay = imported.ToOffset(TimeSpan.FromHours(8)).Date;
                if (recorded > localDay)
                    indicators.Add("FUTURE_LAW_LEVEL_EFFECTIVE_DATE_REPORTED");
            }
        }

        return indicators;
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string StringOf(JsonElement value) =>
        value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText();

    private static string NormalizePcode(string pcode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pcode);
        string canonical = pcode.Trim().ToUpperInvariant();
        if (!PcodePattern.IsMatch(canonical))
            throw new LawSourcesException("INVALID_PCODE", pcode);
        return canonical;
    }

    private static string Sha256File(string path)
    {
        using FileStream stream = File.OpenRead(path);
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
    }

    private static string Sha256Text(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
}