using Judicial3.Domain;
using Judicial3.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Judicial3.Storage.Tests;

public sealed class SourceStoreTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-SourceTests-" + Guid.NewGuid().ToString("N"));
    private string Pathname => Path.Combine(directory, "cases.sqlite3");
    public SourceStoreTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, recursive: true);

    [Fact]
    public void ReopenKeepsOriginalAndSeparatesCases()
    {
        var store = SourceStore.CreateNew(Pathname);
        var first = CaseId.New();
        var second = CaseId.New();
        store.CreateCase(first, "虛構甲案");
        store.CreateCase(second, "虛構乙案");
        var time = DateTimeOffset.Parse("2026-01-01T00:00:00+08:00");
        store.AppendSource(first, 0, "甲原始陳述", time);
        store.AppendSource(first, 1, "甲補充陳述", time.AddDays(1));
        store.AppendSource(second, 0, "乙原始陳述", time);
        var reopened = SourceStore.OpenExisting(Pathname);
        Assert.Equal(new[] { "甲原始陳述", "甲補充陳述" }, reopened.ReadSources(first).Select(s => s.Text));
        Assert.Equal("乙原始陳述", Assert.Single(reopened.ReadSources(second)).Text);
        Assert.Equal(time, reopened.ReadSources(first)[0].RecordedAt);
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Pathname, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode";
        Assert.Equal("wal", command.ExecuteScalar());
    }


    [Fact]
    public void RenameAppendsNameHistoryAndHistoryIsAppendOnly()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "1151101虛構甲涉嫌詐欺案");
        store.RenameCase(id, "1151102虛構甲涉嫌詐欺案（王大明）");
        store.RenameCase(id, "1151102陳〇華涉嫌詐欺案（王大明）");

        var history = store.ReadCaseNameHistory(id);
        Assert.Equal(3, history.Count);
        Assert.Equal("1151101虛構甲涉嫌詐欺案", history[0].Name);
        Assert.Equal("1151102虛構甲涉嫌詐欺案（王大明）", history[1].Name);
        Assert.Equal("1151102陳〇華涉嫌詐欺案（王大明）", history[2].Name);
        Assert.All(history, h => Assert.True(h.RecordedAt > DateTimeOffset.Parse("2026-01-01T00:00:00+08:00")));

        // R-09 F-04：歷史僅追加——UPDATE／DELETE 由觸發器阻擋。
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Pathname, Pooling = false }.ToString());
        connection.Open();
        using var rewrite = connection.CreateCommand();
        rewrite.CommandText = "UPDATE case_name_history SET name = '竄改'";
        Assert.Throws<SqliteException>(() => rewrite.ExecuteNonQuery());
        using var erase = connection.CreateCommand();
        erase.CommandText = "DELETE FROM case_name_history";
        Assert.Throws<SqliteException>(() => erase.ExecuteNonQuery());

        // 重開後歷史仍在（持久化）。
        var reopened = SourceStore.OpenExisting(Pathname);
        Assert.Equal(3, reopened.ReadCaseNameHistory(id).Count);
    }

    [Fact]
    public void T05SourceAdvanceSupersedesPendingAiOperations()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "原始陳述", DateTimeOffset.UtcNow);
        // 以來源 revision 1 記一筆 pending ai_operation
        var op = store.AddAiOperation(id, 1, "AnalysisGenerate", "{\"input\":\"原始陳述\"}", null, null, null, "analysis-v1", "gemini-2.5-flash", DateTimeOffset.UtcNow);
        Assert.Equal("Pending", op.Status);
        // 來源推進到 revision 2 → 落後的 pending 操作轉 Superseded
        store.AppendSource(id, 1, "補充陳述", DateTimeOffset.UtcNow);
        var after = store.GetAiOperation(op.OperationId);
        Assert.Equal("Superseded", after!.Status);
        Assert.Equal("Source advanced", after.DiscardedReason);
        // 晚到的回應不得被接受：Complete 會拒（狀態已非 Pending）
        Assert.Throws<InvalidOperationException>(() => store.CompleteAiOperation(op.OperationId, after.InputDigest, "Analysis", "draft-1", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void StaleRevisionCannotAppendOrChangeExistingSource()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "原始陳述", DateTimeOffset.UtcNow);
        Assert.Throws<InvalidOperationException>(() => store.AppendSource(id, 0, "不應寫入", DateTimeOffset.UtcNow));
        Assert.Equal("原始陳述", Assert.Single(store.ReadSources(id)).Text);
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Pathname, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE source_record SET content='不應覆寫'";
        Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());
        command.CommandText = "DELETE FROM source_record";
        Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());
        command.CommandText = "UPDATE case_record SET id='different-case'";
        Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());
        command.CommandText = "DELETE FROM case_record";
        Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());
        Assert.Equal("原始陳述", Assert.Single(store.ReadSources(id)).Text);
    }

    [Fact]
    public void AppendingSourceAtomicallyStalesOnlyTheSameCasesAnalysis()
    {
        var store = SourceStore.CreateNew(Pathname);
        var first = CaseId.New();
        var second = CaseId.New();
        store.CreateCase(first, "甲案");
        store.CreateCase(second, "乙案");
        store.AppendSource(first, 0, "甲來源", DateTimeOffset.UtcNow);
        store.AppendSource(second, 0, "乙來源", DateTimeOffset.UtcNow);
        var firstDraft = store.AddAnalysisDraft(first, "甲分析", 1);
        var secondDraft = store.AddAnalysisDraft(second, "乙分析", 1);
        store.ReviewAnalysis(first, firstDraft.Id, true);
        Assert.Throws<InvalidOperationException>(() => store.ReviewAnalysis(first, secondDraft.Id, true));
        store.AppendSource(first, 1, "甲補充", DateTimeOffset.UtcNow);

        var reopened = SourceStore.OpenExisting(Pathname);
        Assert.Equal(DraftState.Stale, Assert.Single(reopened.ReadAnalysisDrafts(first)).State);
        Assert.Equal(DraftState.Draft, Assert.Single(reopened.ReadAnalysisDrafts(second)).State);
        Assert.Throws<InvalidOperationException>(() => reopened.ReviewAnalysis(first, firstDraft.Id, true));
        Assert.Throws<InvalidOperationException>(() => reopened.AddAnalysisDraft(first, "過期分析", 1));
    }

    [Fact]
    public void FailedSourceInsertRollsBackRevisionAndDoesNotStaleAnalysis()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "原始來源", DateTimeOffset.UtcNow);
        store.AddAnalysisDraft(id, "原始分析", 1);

        Assert.Throws<SqliteException>(() => store.AppendSource(id, 1, "\0", DateTimeOffset.UtcNow));
        Assert.Equal(DraftState.Draft, Assert.Single(store.ReadAnalysisDrafts(id)).State);
        store.AppendSource(id, 1, "有效補充", DateTimeOffset.UtcNow);
        Assert.Equal(DraftState.Stale, Assert.Single(store.ReadAnalysisDrafts(id)).State);
        Assert.Equal(new[] { "原始來源", "有效補充" }, store.ReadSources(id).Select(s => s.Text));
    }

    [Fact]
    public void CreateNewNeverOverwritesExistingFile()
    {
        File.WriteAllText(Pathname, "既有內容");
        Assert.Throws<IOException>(() => SourceStore.CreateNew(Pathname));
        Assert.Equal("既有內容", File.ReadAllText(Pathname));
    }
}
