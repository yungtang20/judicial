using System.IO.Compression;
using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using Judicial3.Legal.Sources;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class LawRefreshTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "j3-refresh-" + Guid.NewGuid().ToString("N"));

    public LawRefreshTests() => Directory.CreateDirectory(dir);

    public void Dispose() => Directory.Delete(dir, true);

    private static readonly JsonSerializerOptions Json = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private sealed class FeedHandler : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Responses { get; } = new(StringComparer.Ordinal);

        public List<string> Hits { get; } = new();

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri!.AbsoluteUri;
            Hits.Add(url);
            if (Status != HttpStatusCode.OK)
            {
                return Task.FromResult(new HttpResponseMessage(Status)
                {
                    RequestMessage = request,
                    Headers = { Location = new Uri("https://law.moj.gov.tw/elsewhere") }
                });
            }

            if (!Responses.TryGetValue(url, out byte[]? bytes))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound) { RequestMessage = request });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = request,
                Content = new ByteArrayContent(bytes)
            });
        }
    }

    private static byte[] Feed(string kind, string stamp, (string Number, string Text)[] articles)
    {
        var law = new Dictionary<string, object?>
        {
            ["LawLevel"] = kind == "law" ? "法律" : "命令",
            ["LawName"] = "合成法源",
            ["LawURL"] = "https://law.moj.gov.tw/LawClass/LawAll.aspx?pcode=" +
                         (kind == "law" ? "D0080226" : "A0000002"),
            ["LawCategory"] = "測試",
            ["LawModifiedDate"] = "20250101",
            ["LawEffectiveDate"] = "99991231",
            ["LawEffectiveNote"] = "日期另定",
            ["LawAbandonNote"] = "",
            ["LawHistories"] = "測試沿革",
            ["LawArticles"] = articles.Select(article => new Dictionary<string, string>
            {
                ["ArticleType"] = "A", ["ArticleNo"] = article.Number, ["ArticleContent"] = article.Text
            }).ToArray()
        };
        var payload = new Dictionary<string, object?>
        {
            ["UpdateDate"] = stamp,
            ["Laws"] = new[] { law }
        };
        return Zip("Ch" + (kind == "law" ? "Law" : "Order") + ".json",
            JsonSerializer.SerializeToUtf8Bytes(payload, Json));
    }

    private static byte[] Zip(string member, byte[] content)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            using Stream entry = archive.CreateEntry(member).Open();
            entry.Write(content);
        }

        return buffer.ToArray();
    }

    private string Write(string name, byte[] content)
    {
        string path = Path.Combine(dir, name);
        File.WriteAllBytes(path, content);
        return path;
    }

    [Fact]
    public async Task Refresh_never_replaces_baseline_and_maps_changed_official_articles()
    {
        const string stamp = "2025/01/01";
        byte[] law = Feed("law", stamp, new[] { ("43", "合成舊文字"), ("47", "合成舊減免條文") });
        byte[] order = Feed("order", stamp, new[] { ("1", "合成命令") });
        string lawPath = Write("law.zip", law);
        string orderPath = Write("order.zip", order);
        string baseline = Path.Combine(dir, "baseline.sqlite");
        string candidate = Path.Combine(dir, "candidate.sqlite");
        LawSnapshot.Import(lawPath, orderPath, baseline);
        byte[] original = File.ReadAllBytes(baseline);

        var handler = new FeedHandler();
        handler.Responses[LawDatasets.Law.Url] = law;
        handler.Responses[LawDatasets.Order.Url] = order;
        using var client = new HttpClient(handler);

        LawRefreshResult unchanged = await LawRefresh.RefreshAsync(baseline, candidate, client);
        Assert.Equal(LawSourcesContract.UnchangedSourceBytes, unchanged.Status);
        Assert.False(unchanged.CandidateCreated);
        Assert.False(File.Exists(candidate));
        Assert.Equal(new[] { LawDatasets.Law.Url, LawDatasets.Order.Url }, handler.Hits);

        byte[] changedLaw = Feed("law", stamp, new[] { ("43", "合成新文字"), ("47", "合成新減免條文") });
        handler.Responses[LawDatasets.Law.Url] = changedLaw;
        LawRefreshResult changed = await LawRefresh.RefreshAsync(baseline, candidate, client);
        Assert.Equal(LawSourcesContract.CandidateRequiresReview, changed.Status);
        Assert.True(changed.CandidateCreated);
        Assert.False(changed.RulesChanged);
        Assert.NotNull(changed.Import);
        Assert.Equal(changed.SourceZipSha256["law"],
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(changedLaw)).ToLowerInvariant());

        var targets = changed.Impact!.ReviewTargets.ToDictionary(target => target.Target, StringComparer.Ordinal);
        Assert.Equal(new[] { new ImpactReason("D0080226:43", "ARTICLE_TEXT", "CHANGED") },
            targets["special_fraud:amount_review"].Reasons);
        Assert.Equal(new[] { new ImpactReason("D0080226:47", "ARTICLE_TEXT", "CHANGED") },
            targets["special_fraud:confession_review"].Reasons);
        Assert.Equal(original, File.ReadAllBytes(baseline));
        Assert.True(File.Exists(candidate));

        int hitsBefore = handler.Hits.Count;
        LawSourcesException exists = await Assert.ThrowsAsync<LawSourcesException>(() =>
            LawRefresh.RefreshAsync(baseline, candidate, client));
        Assert.Equal("CANDIDATE_ALREADY_EXISTS", exists.Code);
        Assert.Equal(hitsBefore, handler.Hits.Count);

        byte[] mismatchedOrder = Feed("order", "2025/02/01", new[] { ("1", "批次不一致") });
        handler.Responses[LawDatasets.Order.Url] = mismatchedOrder;
        string invalid = Path.Combine(dir, "invalid.sqlite");
        LawSourcesException mismatch = await Assert.ThrowsAsync<LawSourcesException>(() =>
            LawRefresh.RefreshAsync(baseline, invalid, client));
        Assert.Equal("DATASET_PUBLICATION_MISMATCH", mismatch.Code);
        Assert.False(File.Exists(invalid));
        Assert.Equal(original, File.ReadAllBytes(baseline));
    }

    [Fact]
    public async Task Refresh_rejects_redirects_and_empty_downloads_without_creating_a_candidate()
    {
        byte[] law = Feed("law", "2025/01/01", new[] { ("43", "合成") });
        byte[] order = Feed("order", "2025/01/01", new[] { ("1", "合成") });
        string lawPath = Write("law.zip", law);
        string orderPath = Write("order.zip", order);
        string baseline = Path.Combine(dir, "baseline.sqlite");
        string candidate = Path.Combine(dir, "candidate.sqlite");
        LawSnapshot.Import(lawPath, orderPath, baseline);

        var handler = new FeedHandler { Status = HttpStatusCode.Found };
        using var client = new HttpClient(handler);
        LawSourcesException redirect = await Assert.ThrowsAsync<LawSourcesException>(() =>
            LawRefresh.RefreshAsync(baseline, candidate, client));
        Assert.Equal("OFFICIAL_DOWNLOAD_HTTP_FAILED", redirect.Code);
        Assert.False(File.Exists(candidate));

        handler.Status = HttpStatusCode.OK;
        handler.Responses[LawDatasets.Law.Url] = Array.Empty<byte>();
        handler.Responses[LawDatasets.Order.Url] = order;
        LawSourcesException empty = await Assert.ThrowsAsync<LawSourcesException>(() =>
            LawRefresh.RefreshAsync(baseline, candidate, client));
        Assert.Equal("OFFICIAL_DOWNLOAD_EMPTY", empty.Code);
        Assert.False(File.Exists(candidate));
    }
}