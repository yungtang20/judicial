namespace Judicial3.Ai;

/// <summary>
/// 逐案逐類別的一次性出站授權記帳（GLOSSARY：egress-auth）。
/// <para>
/// 首次把真實案件資料送到核准模型前，需人工確認一次；確認後在
/// <c>case:<caseId>:egress-auth:<dataClass></c> 下記帳，同案同類別的後續
/// 出站免逐次確認（wayfinder #16 Q2）。人工確認的 UI/E2E 由 T11 票負責；本型別只提供
/// 記帳與查帳的 seam。
/// </para>
/// </summary>
public interface IEgressAuthorizationStore
{
    /// <summary>此案件的此資料類別是否已獲得出站授權。</summary>
    bool IsClassAuthorized(string caseId, string dataClass);

    /// <summary>記錄一次性授權。同一案件同一類別重複記錄只保留第一次（冪等）。</summary>
    void RecordAuthorization(string caseId, string dataClass, DateTimeOffset approvedAt);
}

/// <summary>記帳鍵的組成規則；呼叫端不應自行拼字串。</summary>
public static class EgressAuthorizationKeys
{
    /// <summary>case:<caseId>:egress-auth:<dataClass></summary>
    public static string SettingKey(string caseId, string dataClass) =>
        $"case:{caseId}:egress-auth:{dataClass}";

    /// <summary>從設定鍵反解資料類別；非 egress-auth 鍵回傳 null。</summary>
    public static string? DataClassFromSettingKey(string settingKey)
    {
        const string marker = ":egress-auth:";
        int at = settingKey.IndexOf(marker, StringComparison.Ordinal);
        return at < 0 ? null : settingKey[(at + marker.Length)..];
    }
}

/// <summary>
/// 以 SystemSetting 為儲存後端的 <see cref="IEgressAuthorizationStore"/>。
/// 鍵與值格式：<c>case:<caseId>:egress-auth:<dataClass></c> = 核准時的 UTC 時間戳（"O"）。
/// 實作不認識 SQLite，任何能讀寫 SystemSetting 的 store 都可替換（真 seam）。
/// </summary>
public sealed class SystemSettingEgressAuthorizationStore : IEgressAuthorizationStore
{
    private readonly Func<string, string?> readSetting;
    private readonly Action<string, string> writeSetting;

    public SystemSettingEgressAuthorizationStore(Func<string, string?> readSetting, Action<string, string> writeSetting)
    {
        this.readSetting = readSetting ?? throw new ArgumentNullException(nameof(readSetting));
        this.writeSetting = writeSetting ?? throw new ArgumentNullException(nameof(writeSetting));
    }

    public bool IsClassAuthorized(string caseId, string dataClass)
    {
        GuardKey(caseId, dataClass);
        return !string.IsNullOrWhiteSpace(readSetting(EgressAuthorizationKeys.SettingKey(caseId, dataClass)));
    }

    public void RecordAuthorization(string caseId, string dataClass, DateTimeOffset approvedAt)
    {
        GuardKey(caseId, dataClass);
        string key = EgressAuthorizationKeys.SettingKey(caseId, dataClass);
        if (!string.IsNullOrWhiteSpace(readSetting(key))) return; // 冪等：只記第一次
        writeSetting(key, approvedAt.ToUniversalTime().ToString("O", System.Globalization.CultureInfo.InvariantCulture));
    }

    private static void GuardKey(string caseId, string dataClass)
    {
        if (string.IsNullOrWhiteSpace(caseId)) throw new ArgumentException("Case ID is required.", nameof(caseId));
        if (string.IsNullOrWhiteSpace(dataClass)) throw new ArgumentException("Data class is required.", nameof(dataClass));
    }
}