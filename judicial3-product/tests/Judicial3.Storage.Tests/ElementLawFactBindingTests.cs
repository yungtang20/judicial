using System.Globalization;
using Judicial3.Domain;
using Judicial3.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Judicial3.Storage.Tests;

/// <summary>
/// T02：schema v15（要件法源綁定、要件↔事實連結、run 法源摘要）。
/// 全部為虛構資料；每個案例使用各自的暫存資料庫。
/// </summary>
public sealed class ElementLawFactBindingTests : IDisposable
{
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-11-16T11:00:00+08:00", CultureInfo.InvariantCulture);
    private const string Digest = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string LawDigest = "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789";
    private const string Text = "虛構案情：報案人稱遭詐欺取財，尚未提出匯款證明。";

    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-ElementLawFactTests-" + Guid.NewGuid().ToString("N"));
    public ElementLawFactBindingTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, recursive: true);
    private string Pathname => Path.Combine(directory, "cases.sqlite3");

    private SqliteConnection OpenRaw()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Pathname, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static long ReadVersion(SqliteConnection connection) => Scalar(connection, "PRAGMA user_version");

    private static long Scalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (long)command.ExecuteScalar()!;
    }

    private static (CaseId Id, SourceRecord Source) Seed(SourceStore store)
    {
        var id = CaseId.New();
        store.CreateCase(id, "虛構案：詐欺疑雲");
        var source = store.AppendSource(id, 0, Text, At);
        return (id, source);
    }

    private static AnalysisElementInput Element(
        IReadOnlyList<FactId>? facts = null,
        string? articleKey = null,
        string? lawVersionId = null,
        LegalVerificationStatus verification = LegalVerificationStatus.LegalSourceUnverified,
        SourceReference? quote = null)
        => new("詐欺取財", "施用詐術", "報案人稱遭詐欺", "", ElementStatus.Unknown, ElementInference.AiInference,
            quote is null ? [] : [quote], facts, articleKey, lawVersionId, verification);

    private static AnalysisRunRecord Run(
        SourceStore store, CaseId id, SourceRecord source, IReadOnlyList<AnalysisElementInput> elements,
        string? legalDigest = LawDigest)
        => store.AddAnalysisRun(id, source.Revision, "rules-v1", "fake-model", Digest, legalDigest,
            operationId: null, requiresHumanReview: true, rawJson: "{}", elements, [], At);

    /// <summary>移除 v15 實體物件並降回 v14，模擬升級前的真實資料庫（元素已存在但無法源欄位）。</summary>
    private void StripBackToVersionFourteen()
    {
        using var connection = OpenRaw();
        Execute(connection, "DROP TABLE IF EXISTS analysis_element_fact");
        Execute(connection, "ALTER TABLE analysis_element DROP COLUMN verification_status");
        Execute(connection, "ALTER TABLE analysis_element DROP COLUMN law_version_id");
        Execute(connection, "ALTER TABLE analysis_element DROP COLUMN article_key");
        Execute(connection, "PRAGMA user_version = 14");
        Assert.Equal(14L, ReadVersion(connection));
    }

    [Fact]
    public void NewDatabaseHasVersionFifteenLawColumnsAndFactLinkTable()
    {
        SourceStore.CreateNew(Pathname);

        using var connection = OpenRaw();
        Assert.Equal(21L, ReadVersion(connection));
        Assert.Equal(3L, Scalar(connection,
            "SELECT COUNT(1) FROM pragma_table_info('analysis_element') WHERE name IN ('article_key', 'law_version_id', 'verification_status')"));
        Assert.Equal(1L, Scalar(connection,
            "SELECT COUNT(1) FROM sqlite_master WHERE type = 'table' AND name = 'analysis_element_fact'"));
    }

    [Fact]
    public void VersionFourteenDatabaseMigratesToFifteenKeepingRunAndFlaggingLegacyElements()
    {
        var store = SourceStore.CreateNew(Pathname);
        var (id, source) = Seed(store);
        var quote = new SourceReference(source.Id, source.Revision, 0, 6);
        var run = Run(store, id, source,
            [Element(articleKey: "中華民國刑法#339#1", lawVersionId: "2026-07-22",
                verification: LegalVerificationStatus.Verified, quote: quote)],
            legalDigest: null);
        StripBackToVersionFourteen();

        var reopened = SourceStore.OpenExisting(Pathname);

        var view = Assert.Single(reopened.ListAnalysisRuns(id));
        Assert.Equal(run.RunId, view.Run.RunId);
        Assert.Equal(Text, Assert.Single(reopened.ReadSources(id)).Text);
        Assert.True(view.Run.IsLegalSourceLegacy);

        // v14 沒有法源欄位：升級只補預設值，不把舊 run 猜成已核驗。
        var element = Assert.Single(view.Elements);
        Assert.Equal(AnalysisElementInput.UnspecifiedArticleKey, element.ArticleKey);
        Assert.Equal(AnalysisElementInput.UnresolvedLawVersionId, element.LawVersionId);
        Assert.Equal(LegalVerificationStatus.LegalSourceUnverified, element.VerificationStatus);
        Assert.Empty(element.FactIds);
        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v14-*.bak"));

        using var connection = OpenRaw();
        Assert.Equal(21L, ReadVersion(connection));
    }

    [Fact]
    public void VersionAboveTwentyOneIsRefusedFailClosed()
    {
        SourceStore.CreateNew(Pathname);
        using (var connection = OpenRaw())
            Execute(connection, "PRAGMA user_version = 22");

        Assert.Throws<InvalidDataException>(() => SourceStore.OpenExisting(Pathname));
    }

    [Fact]
    public void VerifiedUnverifiedAndAbsentBindingsRoundTripWithRunDigest()
    {
        var store = SourceStore.CreateNew(Pathname);
        var (id, source) = Seed(store);
        var quote = new SourceReference(source.Id, source.Revision, 0, 6);

        Run(store, id, source,
        [
            Element(articleKey: "中華民國刑法#339#1", lawVersionId: "2026-07-22",
                verification: LegalVerificationStatus.Verified, quote: quote),
            Element(articleKey: "中華民國刑法#999", quote: quote),
            Element(quote: quote),
        ]);

        var view = Assert.Single(store.ListAnalysisRuns(id));
        Assert.Equal(LawDigest, view.Run.LegalSourceDigest);
        Assert.False(view.Run.IsLegalSourceLegacy);
        Assert.Equal(3, view.Elements.Count);

        var verified = view.Elements[0];
        Assert.Equal("中華民國刑法#339#1", verified.ArticleKey);
        Assert.Equal("2026-07-22", verified.LawVersionId);
        Assert.Equal(LegalVerificationStatus.Verified, verified.VerificationStatus);

        // 模型主張的條號合法但對不到快照：保留原字串，不代填版本。
        var claimed = view.Elements[1];
        Assert.Equal("中華民國刑法#999", claimed.ArticleKey);
        Assert.Equal(AnalysisElementInput.UnresolvedLawVersionId, claimed.LawVersionId);
        Assert.Equal(LegalVerificationStatus.LegalSourceUnverified, claimed.VerificationStatus);

        var absent = view.Elements[2];
        Assert.Equal(AnalysisElementInput.UnspecifiedArticleKey, absent.ArticleKey);
        Assert.Equal(LegalVerificationStatus.LegalSourceUnverified, absent.VerificationStatus);
    }

    [Fact]
    public void VerifiedBindingWithoutResolvedKeyOrVersionIsRejectedAndNothingPersists()
    {
        var store = SourceStore.CreateNew(Pathname);
        var (id, source) = Seed(store);
        AnalysisElementInput[] invalid =
        [
            Element(verification: LegalVerificationStatus.Verified),
            Element(articleKey: AnalysisElementInput.UnspecifiedArticleKey, lawVersionId: "2026-07-22",
                verification: LegalVerificationStatus.Verified),
            Element(articleKey: "中華民國刑法#339#1", lawVersionId: AnalysisElementInput.UnresolvedLawVersionId,
                verification: LegalVerificationStatus.Verified),
            Element(articleKey: "中華民國刑法#339#1", verification: LegalVerificationStatus.Verified),
            Element(articleKey: "刑法339", lawVersionId: "2026-07-22",
                verification: LegalVerificationStatus.Verified),
        ];

        foreach (var element in invalid)
            Assert.Throws<ArgumentException>(() => Run(store, id, source, [element]));

        Assert.Empty(store.ListAnalysisRuns(id));
    }

    [Fact]
    public void FactLinksRoundTripDeduplicatedAndAreAppendOnly()
    {
        var store = SourceStore.CreateNew(Pathname);
        var (id, source) = Seed(store);
        var quote = new SourceReference(source.Id, source.Revision, 0, 6);
        var reported = store.AddFact(id, "報案人稱遭詐欺", FactConfidence.Asserted, FactKind.PartyStatement, [quote]);
        var unproven = store.AddFact(id, "尚未提出匯款證明", FactConfidence.Asserted, FactKind.KnownFact, [quote]);

        Run(store, id, source,
        [
            Element(facts: [reported.Id, unproven.Id, reported.Id], quote: quote),
            Element(quote: quote),
        ]);

        var view = Assert.Single(store.ListAnalysisRuns(id));
        Assert.Equal(new[] { reported.Id, unproven.Id }, view.Elements[0].FactIds);
        Assert.Empty(view.Elements[1].FactIds);

        using var connection = OpenRaw();
        Assert.Equal(2L, Scalar(connection, "SELECT COUNT(1) FROM analysis_element_fact"));
        Assert.Throws<SqliteException>(() => Execute(connection, "UPDATE analysis_element_fact SET fact_id = fact_id"));
        Assert.Throws<SqliteException>(() => Execute(connection, "DELETE FROM analysis_element_fact"));
    }

    [Fact]
    public void FactLinkAcrossCasesAbortsWholeRunWithoutPartialRows()
    {
        var store = SourceStore.CreateNew(Pathname);
        var (id, source) = Seed(store);
        var quote = new SourceReference(source.Id, source.Revision, 0, 6);
        var otherCase = CaseId.New();
        store.CreateCase(otherCase, "虛構案：他案");
        var otherSource = store.AppendSource(otherCase, 0, "他案虛構內容。", At);
        var otherFact = store.AddFact(otherCase, "他案事實", FactConfidence.Asserted, FactKind.KnownFact,
            [new SourceReference(otherSource.Id, otherSource.Revision, 0, 2)]);

        Assert.Throws<SqliteException>(() => Run(store, id, source,
            [Element(facts: [otherFact.Id], quote: quote), Element(quote: quote)]));

        Assert.Empty(store.ListAnalysisRuns(id));
        using var connection = OpenRaw();
        Assert.Equal(0L, Scalar(connection, "SELECT COUNT(1) FROM analysis_run"));
        Assert.Equal(0L, Scalar(connection, "SELECT COUNT(1) FROM analysis_element"));
        Assert.Equal(0L, Scalar(connection, "SELECT COUNT(1) FROM analysis_element_fact"));
    }
}
