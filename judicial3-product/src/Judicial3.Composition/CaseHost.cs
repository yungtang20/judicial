using Judicial3.Application;
using Judicial3.Storage;

namespace Judicial3.Composition;

/// <summary>
/// 組裝根：唯一把桌面介面接到 Judicial3.Storage 實作的地方。桌面不直接參考儲存基礎設施，
/// 只透過這裡取得 Application 層契約（CONTRACTS.md：Desktop → Application → Domain）。
/// </summary>
public static class CaseHost
{
    private static readonly SourceStoreFactory Factory = new();

    /// <summary>開啟（不存在時建立）<paramref name="dataDirectory"/> 內的案件資料庫。</summary>
    public static CaseApplication OpenOrCreate(string dataDirectory) =>
        CaseApplication.OpenOrCreate(Factory, dataDirectory);

    private sealed class SourceStoreFactory : ICaseStoreFactory
    {
        public ICaseStore CreateNew(string databasePath) => SourceStore.CreateNew(databasePath);
        public ICaseStore OpenExisting(string databasePath) => SourceStore.OpenExisting(databasePath);
    }
}
