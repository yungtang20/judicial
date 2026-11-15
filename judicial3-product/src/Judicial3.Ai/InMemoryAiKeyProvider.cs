using System.Collections.Concurrent;

namespace Judicial3.Ai;

/// <summary>本次程式執行期間暫存密鑰；不讀寫磁碟。</summary>
public sealed class InMemoryAiKeyProvider : IAiKeyProvider
{
    private readonly ConcurrentDictionary<string, string> keys = new(StringComparer.Ordinal);

    public void Save(string name, string secret) => keys[name] = secret;

    public string? Load(string name) => keys.TryGetValue(name, out var value) ? value : null;

    public bool Clear(string name) => keys.TryRemove(name, out _);
}
