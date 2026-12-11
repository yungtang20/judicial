using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Judicial3.Ai;

/// <summary>
/// 凍結法源 manifest 的單一條文快照。只承載已核驗條文；未核驗引用不得建立此物件。
/// </summary>
public sealed record LegalArticleSnapshot(
    string ArticleKey,
    string LawName,
    string ArticleNumber,
    int? Paragraph,
    string? CitedAs,
    string VersionDateIso,
    string TextSha256,
    string SnapshotId);

/// <summary>
/// 單一要件引用法源的解析結果。<see cref="Snapshot"/> 非 null 才代表已對上凍結快照；
/// 解析失敗時 <see cref="ArticleKey"/> 保留模型原字串（可為 null），不得代填條號。
/// </summary>
public sealed record LegalCitation(string? ArticleKey, string? LawVersionId, LegalArticleSnapshot? Snapshot)
{
    public bool IsVerified => Snapshot is not null;
}

/// <summary>
/// 解析 AI 契約中的 <c>legalArticleKey</c> 並計算本次 run 的法源摘要。
/// Runtime 目錄由 provider 公開 catalog 建立（<see cref="FromSnapshots"/>，ADR-0013
/// 凍結 manifest 退役切換）；<see cref="Parse"/> 保留供評測/測試讀取凍結 manifest。
/// 解析失敗不是契約錯誤：呼叫端只標 <c>LEGAL_SOURCE_UNVERIFIED</c>，不拒收整批。
/// </summary>
public sealed class LegalSourceCatalog
{
    private static readonly Regex ClaimPattern = new(
        @"^(?<law>[^\s#]{1,60})#(?<article>[0-9]{1,4}(?:-[0-9]{1,4})?)(?:#(?<paragraph>[0-9]{1,2}))?$",
        RegexOptions.CultureInvariant);

    private readonly Dictionary<string, LegalArticleSnapshot> articles;

    private LegalSourceCatalog(Dictionary<string, LegalArticleSnapshot> articles, bool isAvailable)
    {
        this.articles = articles;
        IsAvailable = isAvailable;
    }

    /// <summary>manifest 無法載入時的 fail-open 目錄：所有引用皆標未核驗，不阻斷本機作業。</summary>
    public static LegalSourceCatalog Empty { get; } = new(new Dictionary<string, LegalArticleSnapshot>(StringComparer.Ordinal), false);

    public bool IsAvailable { get; }

    public int VerifiedArticleCount => articles.Count;

    /// <summary>契約層格式檢查；格式錯誤由契約整批拒收，不進入解析。</summary>
    public static bool IsWellFormedClaim(string? key) =>
        !string.IsNullOrWhiteSpace(key) && key.Length <= 80 && ClaimPattern.IsMatch(key.Trim());

    public static LegalSourceCatalog LoadFromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Parse(File.ReadAllText(path));
    }

    public static LegalSourceCatalog Parse(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("articles", out var articles) ||
            articles.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("Legal source manifest has no articles array.");

        var catalog = new Dictionary<string, LegalArticleSnapshot>(StringComparer.Ordinal);
        foreach (var article in articles.EnumerateArray())
        {
            if (article.ValueKind != JsonValueKind.Object) continue;
            if (!article.TryGetProperty("status", out var status) || status.GetString() != "VERIFIED") continue;
            string articleKey = RequiredString(article, "articleKey");
            string lawName = RequiredString(article, "lawName");
            string articleNumber = RequiredString(article, "articleNumber");
            string? citedAs = OptionalString(article, "citedAs");
            string version = RequiredString(article, "lawVersionDateISO");
            string textSha256 = RequiredString(article, "textSha256");
            string snapshotId = RequiredString(article, "snapshotId");
            string text = RequiredString(article, "text");
            string computedHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
            if (!string.Equals(computedHash, textSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Legal article '{articleKey}' has an invalid textSha256.");
            int? paragraph = article.TryGetProperty("paragraph", out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out int value)
                ? value
                : null;
            if (!catalog.TryAdd(articleKey, new LegalArticleSnapshot(
                articleKey, lawName, articleNumber, paragraph, citedAs, version, textSha256, snapshotId)))
                throw new InvalidDataException($"Duplicate legal article key '{articleKey}'.");
        }
        return new LegalSourceCatalog(catalog, true);
    }

    /// <summary>
    /// 由已核驗快照集合建立目錄（provider 公開 catalog 映射用，ADR-0013 退役切換）。
    /// 重複 ArticleKey 僅保留首筆；isAvailable 恆 true（呼叫端已確認來源載入成功）。
    /// </summary>
    public static LegalSourceCatalog FromSnapshots(IEnumerable<LegalArticleSnapshot> snapshots)
    {
        ArgumentNullException.ThrowIfNull(snapshots);
        var catalog = new Dictionary<string, LegalArticleSnapshot>(StringComparer.Ordinal);
        foreach (LegalArticleSnapshot snapshot in snapshots)
        {
            catalog.TryAdd(snapshot.ArticleKey, snapshot);
        }

        return new LegalSourceCatalog(catalog, true);
    }

    /// <summary>
    /// 解析模型主張。空白／缺值回傳 null 鍵；格式合法但對不到快照者保留原字串並標未核驗。
    /// 主張項次時，快照必須明確標示相同項次；否則保留主張並標未核驗。
    /// </summary>
    public LegalCitation Resolve(string? claimedKey)
    {
        if (string.IsNullOrWhiteSpace(claimedKey)) return new(null, null, null);
        string claim = claimedKey.Trim();
        Match match = ClaimPattern.Match(claim);
        if (!match.Success) return new(claim, null, null);

        string baseKey = $"{match.Groups["law"].Value}#{match.Groups["article"].Value}";
        if (!articles.TryGetValue(baseKey, out var snapshot)) return new(claim, null, null);

        int? claimedParagraph = match.Groups["paragraph"].Success
            ? int.Parse(match.Groups["paragraph"].Value, System.Globalization.CultureInfo.InvariantCulture)
            : null;
        if (claimedParagraph is not null && snapshot.Paragraph != claimedParagraph)
            return new(claim, null, null);

        int? canonicalParagraph = claimedParagraph ?? snapshot.Paragraph;
        string canonicalKey = canonicalParagraph is int paragraph ? $"{baseKey}#{paragraph}" : baseKey;
        return new(canonicalKey, snapshot.VersionDateIso, snapshot);
    }

    /// <summary>
    /// 本次 run 引用法源的 canonical 摘要：條號（含項）＋版本日＋條文雜湊，去重、Ordinal 排序後
    /// 以 LF 串接再取 SHA-256。同一組引用與輸入順序無關；無已核驗引用時為空字串的 SHA-256。
    /// </summary>
    public static string ComputeDigest(IEnumerable<LegalArticleSnapshot> snapshots)
    {
        ArgumentNullException.ThrowIfNull(snapshots);
        var canonical = snapshots
            .Select(snapshot => $"{CanonicalKey(snapshot)}|{snapshot.VersionDateIso}|{snapshot.TextSha256}")
            .Distinct(StringComparer.Ordinal)
            .OrderBy(value => value, StringComparer.Ordinal);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", canonical)))).ToLowerInvariant();
    }

    private static string CanonicalKey(LegalArticleSnapshot snapshot) =>
        snapshot.Paragraph is int paragraph ? $"{snapshot.ArticleKey}#{paragraph}" : snapshot.ArticleKey;

    private static string RequiredString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
            throw new InvalidDataException($"Legal source manifest is missing '{name}'.");
        return value.GetString()!;
    }

    /// <summary>顯示用引用字串可為 null（例：洗錢防制法#19 的 citedAs 未填）；不得因此拒收已核驗條文。</summary>
    private static string? OptionalString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()
            : null;
}
