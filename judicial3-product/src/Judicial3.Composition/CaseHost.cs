using System.Net.Http;
using Judicial3.Ai;
using Judicial3.Application;
using Judicial3.Legal;
using Judicial3.Privacy;
using Judicial3.Storage;

namespace Judicial3.Composition;

/// <summary>
/// 組裝根：唯一把桌面介面接到儲存與 AI 出站實作的地方。
/// Desktop 只透過這裡取得 Application 層契約與 AI 出站 gateway（CONTRACTS.md：Desktop → Application → Domain）。
/// </summary>
public static class CaseHost
{
    private static readonly SourceStoreFactory Factory = new();

    /// <summary>
    /// 出站核准基線的現行骨架（2026-11-11 業務所有者確認、欄位待補）。
    /// <c>ApprovalExpiry</c> 依核准紀錄第 3 節「由呼叫端傳入，文件到手後校正」——
    /// 文件未到前以 2027-11-11 占位；取得文件後在此單點更新，不改 gateway 行為。
    /// </summary>
    private static readonly DateOnly ApprovalExpiry = new(2027, 11, 11);

    /// <summary>出站使用的核准基線；真實案件出站靠它，缺件時僅虛構資料可通行。</summary>
    public static ApprovalBaseline EgressApprovalBaseline =>
        ApprovalBaseline.AgencyApprovedSkeleton(ApprovalExpiry);

    /// <summary>建立指定案件的 AI 出站 gateway（取密走 DPAPI，provider 依 <paramref name="providerName"/> 選 adapter）。</summary>
    public static AiGateway BuildAiGateway(Guid caseId, string providerName, IAiKeyProvider keys, HttpClient http,
        bool syntheticOnly = false)
    {
        PrivacyGateway privacy = new(caseId, EgressApprovalBaseline);
        Func<string> keySupplier = () => keys.Load("ai-api-key") ?? string.Empty;
        IAiClient client = providerName switch
        {
            "NVIDIA" => new NvidiaClient(http, keySupplier),
            "Gemini" => new GeminiClient(http, keySupplier),
            "LightVela" => new LightVelaClient(http, keySupplier),
            _ => throw new ArgumentException("未知 AI 供應商。", nameof(providerName))
        };
        return new AiGateway(keys, privacy, client, caseId.ToString("D"), syntheticOnly);
    }

    /// <summary>DPAPI 密鑰 provider（唯一真實 adapter）。</summary>
    public static IAiKeyProvider BuildAiKeyProvider(string secretsDirectory) =>
        new DpapiSecretStore(secretsDirectory);

    /// <summary>
    /// 依環境變數建立法律技能 MCP client（ADR-0013 Phase 3.5）：
    /// JUDICIAL3_LEGAL_MCP_FILE / _ARGS / _WORKDIR 三者缺一即回傳 null，走既有離線路徑。
    /// 建立的 client 由呼叫端擁有；經 OpenOrCreate 建立者隨應用程式生命週期，
    /// App 結束時管道關閉、provider 子行程跟隨結束。
    /// </summary>
    public static ILegalSkillClient? BuildLegalSkillClient()
    {
        string? file = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_FILE");
        string? args = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_ARGS");
        string? workDir = Environment.GetEnvironmentVariable("JUDICIAL3_LEGAL_MCP_WORKDIR");
        if (string.IsNullOrWhiteSpace(file) || string.IsNullOrWhiteSpace(args) || string.IsNullOrWhiteSpace(workDir))
        {
            return null;
        }

        return McpLegalSkillClient.Start(file, workDir, args.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>開啟（不存在時建立）<paramref name="dataDirectory"/> 內的案件資料庫。</summary>
    public static CaseApplication OpenOrCreate(string dataDirectory) =>
        CaseApplication.OpenOrCreate(Factory, dataDirectory, BuildLegalSkillClient());

    /// <summary>開啟案件資料庫並注入指定的法律技能 client（測試替身或外部組裝使用）。</summary>
    public static CaseApplication OpenOrCreate(string dataDirectory, ILegalSkillClient? legalSkillClient) =>
        CaseApplication.OpenOrCreate(Factory, dataDirectory, legalSkillClient);

    private sealed class SourceStoreFactory : ICaseStoreFactory
    {
        public ICaseStore CreateNew(string databasePath) => SourceStore.CreateNew(databasePath);
        public ICaseStore OpenExisting(string databasePath) => SourceStore.OpenExisting(databasePath);
    }
}
