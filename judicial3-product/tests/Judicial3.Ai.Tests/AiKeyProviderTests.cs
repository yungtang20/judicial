using Judicial3.Ai;
using Xunit;

namespace Judicial3.Ai.Tests;

// Q8 決定的 seam：IAiKeyProvider。DPAPI（DpapiSecretStore）是真實 adapter；
// in-memory Fake 是第二支；兩 adapter ＝ 真 seam。取密／存密／清密三操作都要可經 Fake 測試。
public sealed class AiKeyProviderTests
{
    private sealed class FakeAiKeyProvider : IAiKeyProvider
    {
        public Dictionary<string, string> Secrets { get; } = new(StringComparer.Ordinal);

        public void Save(string name, string secret) => Secrets[name] = secret;

        public string? Load(string name) =>
            Secrets.TryGetValue(name, out var value) ? value : null;

        public bool Clear(string name) => Secrets.Remove(name);
    }

    private sealed class TempScope : IDisposable
    {
        public TempScope(string path)
        {
            Path = path;
            Directory.CreateDirectory(path);
        }

        public string Path { get; }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }

    [Fact]
    public void LoadSaveClearRoundTripThroughInterface()
    {
        IAiKeyProvider provider = new FakeAiKeyProvider();
        Assert.Null(provider.Load("ai-api-key"));
        provider.Save("ai-api-key", "secret-value");
        Assert.Equal("secret-value", provider.Load("ai-api-key"));
        Assert.True(provider.Clear("ai-api-key"));
        Assert.Null(provider.Load("ai-api-key"));
        Assert.False(provider.Clear("ai-api-key"));
    }

    [Fact]
    public void DpapiSecretStoreImplementsTheInterface()
    {
        // 真實 adapter 必須滿足同一 interface；DPAPI 值往返在既有 DpapiSecretStoreTests 覆蓋，
        // 這裡只證明它可當 IAiKeyProvider 注入（type seam）。
        using var scope = new TempScope(Path.Combine(Path.GetTempPath(), "judicial3-key-" + Guid.NewGuid().ToString("N")));
        IAiKeyProvider dpapi = new DpapiSecretStore(scope.Path);
        dpapi.Save("ai-api-key", "roundtrip");
        Assert.Equal("roundtrip", dpapi.Load("ai-api-key"));
        Assert.True(dpapi.Clear("ai-api-key"));
    }
}
