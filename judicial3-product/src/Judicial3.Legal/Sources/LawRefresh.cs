using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json.Serialization;

namespace Judicial3.Legal.Sources;

public sealed record LawRefreshResult(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("candidate_created")] bool CandidateCreated,
    [property: JsonPropertyName("source_zip_sha256")] IReadOnlyDictionary<string, string> SourceZipSha256,
    [property: JsonPropertyName("rules_changed")] bool RulesChanged,
    [property: JsonPropertyName("import")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    SnapshotImportResult? Import = null,
    [property: JsonPropertyName("impact")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    LawImpactReport? Impact = null);

/// <summary>
/// Stages a candidate snapshot from the two official endpoints. The baseline is never
/// replaced, redirects and non-200 responses are rejected, downloads are size- and
/// time-bounded, and identical source bytes leave no candidate behind.
/// </summary>
public static class LawRefresh
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(90);
    private const int ChunkBytes = 256 * 1024;

    public static async Task<LawRefreshResult> RefreshAsync(
        string baselinePath,
        string candidatePath,
        HttpClient client,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baselinePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(candidatePath);
        ArgumentNullException.ThrowIfNull(client);

        string candidate = Path.GetFullPath(candidatePath);
        IReadOnlyDictionary<string, string> previous = LawSnapshot.FeedDigests(baselinePath);
        if (File.Exists(candidate) || Directory.Exists(candidate))
            throw new LawSourcesException("CANDIDATE_ALREADY_EXISTS", candidate);

        string directory = Path.Combine(Path.GetTempPath(), "j3-laws-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var received = new Dictionary<string, string>(StringComparer.Ordinal);
            var files = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (LawDataset dataset in LawDatasets.All)
            {
                string kind = KindOf(dataset);
                string path = Path.Combine(directory, kind + ".zip");
                received[kind] = await DownloadAsync(client, dataset.Url, path, cancellationToken)
                    .ConfigureAwait(false);
                files[kind] = path;
            }

            bool unchanged = previous.Count == received.Count
                             && received.All(pair => previous.TryGetValue(pair.Key, out string? digest)
                                                     && string.Equals(digest, pair.Value, StringComparison.Ordinal));
            if (unchanged)
            {
                return new LawRefreshResult(
                    LawSourcesContract.UnchangedSourceBytes, false, received, false);
            }

            SnapshotImportResult imported =
                LawSnapshot.Import(files["law"], files["order"], candidate);
            LawImpactReport impact = LawImpact.Assess(baselinePath, candidate);
            return new LawRefreshResult(
                LawSourcesContract.CandidateRequiresReview, true, received, false, imported, impact);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static async Task<string> DownloadAsync(
        HttpClient client, string url, string destination, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Budget);
        using HttpResponseMessage response = await client
            .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, deadline.Token)
            .ConfigureAwait(false);
        if (response.StatusCode != System.Net.HttpStatusCode.OK
            || !string.Equals(response.RequestMessage?.RequestUri?.AbsoluteUri, url, StringComparison.Ordinal))
            throw new LawSourcesException("OFFICIAL_DOWNLOAD_HTTP_FAILED", url);

        await using Stream source = await response.Content.ReadAsStreamAsync(deadline.Token)
            .ConfigureAwait(false);
        await using var stream = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var block = new byte[ChunkBytes];
        long size = 0;
        int read;
        while ((read = await source.ReadAsync(block, deadline.Token).ConfigureAwait(false)) > 0)
        {
            size += read;
            if (size > LawSourcesContract.MaxFeedZipBytes || stopwatch.Elapsed > Budget)
                throw new LawSourcesException("OFFICIAL_DOWNLOAD_BUDGET_EXCEEDED", url);
            await stream.WriteAsync(block.AsMemory(0, read), deadline.Token).ConfigureAwait(false);
            hash.AppendData(block, 0, read);
        }

        if (size == 0)
            throw new LawSourcesException("OFFICIAL_DOWNLOAD_EMPTY", url);
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static string KindOf(LawDataset dataset) =>
        string.Equals(dataset.Member, LawDatasets.Law.Member, StringComparison.Ordinal) ? "law" : "order";
}