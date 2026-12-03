namespace Judicial3.Ai;

/// <summary>
/// AI API key 存取 seam。DPAPI（<see cref="DpapiSecretStore"/>）是真實 adapter；
/// 測試與本機預覽用 in-memory adapter。Key 值不得進入日誌、錯誤訊息或測試產物。
/// </summary>
public interface IAiKeyProvider
{
    void Save(string name, string secret);

    /// <summary>讀取密鑰；未設定回 null。</summary>
    string? Load(string name);

    /// <summary>清除密鑰；不存在回 false。</summary>
    bool Clear(string name);
}
