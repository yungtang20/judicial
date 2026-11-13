using Judicial3.Ai;
using Xunit;

namespace Judicial3.Ai.Tests;

public sealed class DpapiSecretStoreTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-Secrets-" + Guid.NewGuid().ToString("N"));
    public DpapiSecretStoreTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, recursive: true);

    [Fact]
    public void SaveLoadAndClearRoundTripWithEncryptedBytes()
    {
        var store = new DpapiSecretStore(directory);
        store.Save("gemini-key", "測試用金鑰值");
        byte[] bytes = File.ReadAllBytes(Path.Combine(directory, "gemini-key.dpapi"));
        Assert.NotEmpty(bytes);
        Assert.DoesNotContain("測試用金鑰值", System.Text.Encoding.UTF8.GetString(bytes));
        Assert.Equal("測試用金鑰值", store.Load("gemini-key"));
        Assert.True(store.Clear("gemini-key"));
        Assert.Null(store.Load("gemini-key"));
        Assert.False(store.Clear("gemini-key"));
    }

    [Fact]
    public void FileNameTraversalAndUnknownNameAreHandled()
    {
        var store = new DpapiSecretStore(directory);
        Assert.Throws<ArgumentException>(() => store.Save("../escape", "值"));
        Assert.Null(store.Load("missing-key"));
    }
}
