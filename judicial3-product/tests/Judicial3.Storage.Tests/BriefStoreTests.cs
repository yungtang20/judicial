using Judicial3.Domain;
using Judicial3.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Judicial3.Storage.Tests;

public sealed class BriefStoreTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-BriefTests-" + Guid.NewGuid().ToString("N"));
    public BriefStoreTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, recursive: true);
    private string Pathname => Path.Combine(directory, "cases.sqlite3");

    [Fact]
    public void StaleBriefCannotBeConfirmedAndSourcesMustExist()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源文字內容", DateTimeOffset.UtcNow);
        var brief = store.AddBrief(id, DocumentSlot.Acceptance, source.Revision, new[]
        {
            new BriefSection(0, "一、受理案由", "內容", new[] { new SourceReference(source.Id, source.Revision, 0, 4) })
        });
        store.AppendSource(id, 1, "補充來源", DateTimeOffset.UtcNow);
        Assert.Throws<InvalidOperationException>(() => store.ReviewBrief(id, brief.Id, DraftState.Confirmed));
        var staleBrief = Assert.Single(store.ListBriefs(id));
        Assert.Equal(DraftState.Draft, staleBrief.State);
        Assert.Equal(1, staleBrief.SourceRevision);
    }

    /// <summary>
    /// 單一 section 的條陳（UI「保存條陳」產生的形狀）讀回時必須帶回內文與來源引用：
    /// ListBriefs 曾把第一列的 brief_section 資料丟掉，導致單一 section 條陳讀回為空。
    /// </summary>
    [Fact]
    public void SingleSectionBriefIsReadBackWithContentAndSources()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源文字內容", DateTimeOffset.UtcNow);
        var brief = store.AddBrief(id, DocumentSlot.Acceptance, source.Revision, new[]
        {
            new BriefSection(0, "一、受理案由", "虛構條陳內文", new[] { new SourceReference(source.Id, source.Revision, 0, 4) })
        });
        store.ReviewBrief(id, brief.Id, DraftState.Confirmed);

        var read = Assert.Single(store.ListBriefs(id));
        var section = Assert.Single(read.Sections);
        Assert.Equal(0, section.Order);
        Assert.Equal("一、受理案由", section.Heading);
        Assert.Equal("虛構條陳內文", section.Text);
        var reference = Assert.Single(section.Sources);
        Assert.Equal(source.Id, reference.SourceId);
        Assert.Equal(source.Revision, reference.Revision);
    }

    /// <summary>多 section 條陳原本就會累積；確認修正未破壞既有路徑。</summary>
    [Fact]
    public void MultiSectionBriefIsReadBackWithAllSections()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源文字內容", DateTimeOffset.UtcNow);
        store.AddBrief(id, DocumentSlot.Solved, source.Revision, new[]
        {
            new BriefSection(0, "一、案由", "第一段", []),
            new BriefSection(1, "二、後續處置", "第二段", []),
            new BriefSection(2, "三、處理員警", "第三段", [])
        });

        var read = Assert.Single(store.ListBriefs(id));
        Assert.Equal(3, read.Sections.Count);
        Assert.Equal(["第一段", "第二段", "第三段"], read.Sections.OrderBy(s => s.Order).Select(s => s.Text));
    }

    [Fact]
    public void BriefSectionSourceMustBelongToSameCase()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        var other = CaseId.New();
        store.CreateCase(id, "甲案");
        store.CreateCase(other, "乙案");
        var foreign = store.AppendSource(other, 0, "乙的來源文字", DateTimeOffset.UtcNow);
        store.AppendSource(id, 0, "甲的來源文字", DateTimeOffset.UtcNow);
        Assert.ThrowsAny<Exception>(() =>
            store.AddBrief(id, DocumentSlot.Acceptance, 1, new[]
            {
                new BriefSection(0, "一、案由", "內容", new[] { new SourceReference(foreign.Id, foreign.Revision, 0, 1) })
            }));
        Assert.Empty(store.ListBriefs(id));
    }

    [Fact]
    public void BriefIsAppendOnlyInDatabase()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "來源文字內容", DateTimeOffset.UtcNow);
        var brief = store.AddBrief(id, DocumentSlot.Acceptance, source.Revision, new[]
        {
            new BriefSection(0, "一、案由", "內容", new[] { new SourceReference(source.Id, source.Revision, 0, 2) })
        });

        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Pathname, Pooling = false }.ToString());
        connection.Open();

        using var probe = connection.CreateCommand();
        probe.CommandText = "SELECT COUNT(1) FROM sqlite_master WHERE type = 'trigger' AND name IN ('brief_section_no_rewrite', 'document_no_rewrite', 'brief_no_delete', 'document_no_delete')";
        Assert.Equal(4, (long)(probe.ExecuteScalar() ?? 0L));

        // 1. brief_section 禁止改寫（已有 AddBrief 插入的一列）
        using var cmdUpdateSection = connection.CreateCommand();
        cmdUpdateSection.CommandText = "UPDATE brief_section SET content='改寫'";
        Assert.Throws<SqliteException>(() => cmdUpdateSection.ExecuteNonQuery());

        // 2. brief 禁止刪除
        using var cmdDeleteBrief = connection.CreateCommand();
        cmdDeleteBrief.CommandText = "DELETE FROM brief";
        Assert.Throws<SqliteException>(() => cmdDeleteBrief.ExecuteNonQuery());

        // 3. document_version 禁止刪除（先寫入一筆，確保 DELETE 命中列）
        using var cmdInsertDoc = connection.CreateCommand();
        cmdInsertDoc.CommandText = "INSERT INTO document_version(id, case_id, slot, version_number, file_name, sha256, bytes, stored_at, is_active) VALUES('doc-1', '" +
            id.Value.ToString("D") + "', 'Acceptance', 1, 'test.docx', 'HASH123', 100, '2026-01-01T00:00:00Z', 0)";
        cmdInsertDoc.ExecuteNonQuery();

        using var cmdDeleteDoc = connection.CreateCommand();
        cmdDeleteDoc.CommandText = "DELETE FROM document_version";
        Assert.Throws<SqliteException>(() => cmdDeleteDoc.ExecuteNonQuery());

        Assert.Single(store.ListBriefs(id));
        Assert.Equal(brief.Id, store.ListBriefs(id)[0].Id);
    }

    [Fact]
    public void OnlyOneActiveVersionPerSlotAndActivationSwitchesCorrectly()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "甲案");
        var first = store.AddDocumentVersion(id, DocumentSlot.Acceptance, "受理-1.docx", "AAA", 10);
        var second = store.AddDocumentVersion(id, DocumentSlot.Acceptance, "受理-2.docx", "BBB", 11);
        Assert.Equal(1, first.VersionNumber);
        Assert.Equal(2, second.VersionNumber);

        // 同一案同一槽位相同版本號不可重複
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Pathname, Pooling = false }.ToString()))
        {
            connection.Open();
            using var dup = connection.CreateCommand();
            dup.CommandText = "INSERT INTO document_version(id, case_id, slot, version_number, file_name, sha256, bytes, stored_at, is_active) VALUES('dup', '" +
                id.Value.ToString("D") + "', 'Acceptance', 1, 'dup.docx', 'CCC', 12, '2026-01-01T00:00:00Z', 0)";
            Assert.Throws<SqliteException>(() => dup.ExecuteNonQuery());
        }

        store.ActivateDocumentVersion(id, first.Id);
        var active = store.ListDocumentVersions(id).Where(v => v.IsActive).ToArray();
        Assert.Single(active);
        Assert.Equal(first.Id, active[0].Id);

        // 激活第二版，第一版自動變更為非 active
        store.ActivateDocumentVersion(id, second.Id);
        active = store.ListDocumentVersions(id).Where(v => v.IsActive).ToArray();
        Assert.Single(active);
        Assert.Equal(second.Id, active[0].Id);

        // 跨案相同版本號可共存
        var other = CaseId.New();
        store.CreateCase(other, "乙案");
        var otherDoc = store.AddDocumentVersion(other, DocumentSlot.Acceptance, "乙.docx", "DDD", 12);
        Assert.Equal(1, otherDoc.VersionNumber);
        Assert.Single(store.ListDocumentVersions(other));
    }

    [Fact]
    public void ActivatingOneSlotDoesNotDeactivateOtherSlots()
    {
        // 票 07 F-02：三槽位各一個當前有效版本（R-11）——啟用一個槽位不得清掉其他槽位的 active。
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var acceptance = store.AddDocumentVersion(id, DocumentSlot.Acceptance, "受理.docx", "AAA", 10);
        var solved = store.AddDocumentVersion(id, DocumentSlot.Solved, "破獲.docx", "BBB", 11);
        var transfer = store.AddDocumentVersion(id, DocumentSlot.Transfer, "移送.docx", "CCC", 12);

        store.ActivateDocumentVersion(id, acceptance.Id);
        var active = store.ListDocumentVersions(id).Where(v => v.IsActive).ToArray();
        Assert.Single(active);
        Assert.Equal(acceptance.Id, active[0].Id);

        store.ActivateDocumentVersion(id, solved.Id);
        active = store.ListDocumentVersions(id).Where(v => v.IsActive).ToArray();
        Assert.Equal(2, active.Length);
        Assert.Contains(active, v => v.Slot == DocumentSlot.Acceptance && v.Id == acceptance.Id);
        Assert.Contains(active, v => v.Slot == DocumentSlot.Solved && v.Id == solved.Id);

        store.ActivateDocumentVersion(id, transfer.Id);
        active = store.ListDocumentVersions(id).Where(v => v.IsActive).ToArray();
        Assert.Equal(3, active.Length);
    }

    [Fact]
    public void SourceRevisionMarksConfirmedBriefsStale()
    {
        // 票 07 F-03（R-12）：來源修訂後，落後的已確認條陳轉 Stale。
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "原始虛構來源", DateTimeOffset.UtcNow);
        store.AddBrief(id, DocumentSlot.Acceptance, source.Revision, [new BriefSection(0, "一、案由", "虛構內容", [])]);
        store.ReviewBrief(id, Assert.Single(store.ListBriefs(id)).Id, DraftState.Confirmed);

        store.AppendSource(id, 1, "補充虛構來源", DateTimeOffset.UtcNow);

        var brief = Assert.Single(store.ListBriefs(id));
        Assert.Equal(DraftState.Stale, brief.State);

        // Stale 條陳不可直接定稿；以新 revision 重新建立並確認為新版本。
        Assert.Throws<InvalidOperationException>(() => store.ReviewBrief(id, brief.Id, DraftState.Confirmed));
        store.AddBrief(id, DocumentSlot.Acceptance, 2, [new BriefSection(0, "一、案由", "依新來源重擬", [])]);
        var replacement = Assert.Single(store.ListBriefs(id), b => b.SourceRevision == 2);
        store.ReviewBrief(id, replacement.Id, DraftState.Confirmed);
        Assert.Equal(DraftState.Confirmed, Assert.Single(store.ListBriefs(id), b => b.SourceRevision == 2).State);
    }
}
