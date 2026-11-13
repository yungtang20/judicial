using System.Security.Cryptography;
using Judicial3.Domain;
using Judicial3.Storage;
using Xunit;

namespace Judicial3.Storage.Tests;

public sealed class SnapshotTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-SnapshotTests-" + Guid.NewGuid().ToString("N"));
    public SnapshotTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, recursive: true);

    [Fact]
    public void SnapshotCanBeOpenedSeparatelyAndNeverOverwrites()
    {
        string source = Path.Combine(directory, "source.sqlite3");
        string backup = Path.Combine(directory, "backup.sqlite3");
        var store = SourceStore.CreateNew(source);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "原始來源", DateTimeOffset.UtcNow);
        string expectedHash = store.BackupSqliteToNewFile(backup);
        using (var input = File.OpenRead(backup))
            Assert.Equal(expectedHash, Convert.ToHexString(SHA256.HashData(input)));
        store.AppendSource(id, 1, "快照後新增的來源", DateTimeOffset.UtcNow);
        var restored = SourceStore.OpenExisting(backup);
        Assert.Equal("原始來源", Assert.Single(restored.ReadSources(id)).Text);
        Assert.Throws<IOException>(() => store.BackupSqliteToNewFile(backup));
        Assert.Equal("原始來源", Assert.Single(restored.ReadSources(id)).Text);
    }

    [Fact]
    public void ExistingDestinationSidecarIsNotOverwritten()
    {
        string source = Path.Combine(directory, "source.sqlite3");
        string backup = Path.Combine(directory, "backup.sqlite3");
        File.WriteAllText(backup + "-wal", "不要覆寫");
        var store = SourceStore.CreateNew(source);
        Assert.Throws<IOException>(() => store.BackupSqliteToNewFile(backup));
        Assert.Equal("不要覆寫", File.ReadAllText(backup + "-wal"));
        Assert.False(File.Exists(backup));
    }
}
