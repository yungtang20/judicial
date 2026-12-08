using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace Judicial3.UiHarness;

internal static class OfflineResearchE2E
{
    private const string CaseName = "虛構離線詐欺債務研究";
    private const string Source1 = "虛構：甲向乙借款並約定還款；乙主張甲自始詐欺，雙方對借款當時意圖有爭議。";
    private const string Source2 = "虛構補充：另提出借據與催款紀錄，借款當時意圖仍待查。";

    public static int Run(string[] args)
    {
        string desktopExe = Phase3E2E.ResolveDesktopExe(args);
        string evidencePath = Phase3E2E.Option(args, "--evidence")
            ?? Path.Combine(Path.GetTempPath(), "judicial3-offline-research-e2e.json");
        string dataDirectory = Path.Combine(Path.GetTempPath(), "judicial3-offline-research-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataDirectory);
        var evidence = new Dictionary<string, object?>
        {
            ["schema"] = "judicial3-offline-research-e2e/v1",
            ["status"] = "FAIL",
            ["startedAtUtc"] = DateTimeOffset.UtcNow.ToString("O"),
            ["desktopExe"] = desktopExe,
            ["dataDirectory"] = dataDirectory,
            ["externalAiProviderUsed"] = false,
            ["checks"] = new List<object>()
        };
        var checks = (List<object>)evidence["checks"]!;
        string? caseId = null;
        string? runId = null;
        int port = Phase3E2E.FreePort();

        try
        {
            Program.EnsureNoDesktopProcess();
            var proc = Phase3E2E.StartDesktop(desktopExe, dataDirectory, port);
            try
            {
                using var cdp = CdpClient.AttachAsync(port, TimeSpan.FromSeconds(120)).GetAwaiter().GetResult();
                Phase3E2E.WaitForAppReadyAsync(cdp).GetAwaiter().GetResult();
                cdp.ClickAsync("#btn-workspace-create").GetAwaiter().GetResult();
                cdp.WaitForAsync("!document.getElementById('modal-create-case').hidden", "建立案件彈窗", TimeSpan.FromSeconds(20)).GetAwaiter().GetResult();
                cdp.ReplaceTextAsync("#modal-input-case-name", CaseName).GetAwaiter().GetResult();
                cdp.ClickAsync("#btn-submit-create-case").GetAwaiter().GetResult();
                caseId = cdp.WaitCaseIdAsync(TimeSpan.FromSeconds(60)).GetAwaiter().GetResult();
                evidence["caseId"] = caseId;
                checks.Add(Check("建案", caseId));

                cdp.ClickTabAsync("case-data").GetAwaiter().GetResult();
                cdp.ReplaceTextAsync("#source-text", Source1).GetAwaiter().GetResult();
                evidence["sourceInputBeforeAppend"] = cdp.TextAsync("#source-text").GetAwaiter().GetResult();
                cdp.ClickAsync("#btn-append-source").GetAwaiter().GetResult();
                evidence["sourceListAfterAppend"] = cdp.TextAsync("#sources-list").GetAwaiter().GetResult();
                evidence["toastAfterAppend"] = cdp.TextAsync("#toast-message").GetAwaiter().GetResult();
                cdp.WaitForAsync("document.getElementById('sources-list').textContent.includes('借款當時意圖有爭議')",
                    "保存案情來源", TimeSpan.FromSeconds(40)).GetAwaiter().GetResult();
                checks.Add(Check("保存案情來源", "revision 1"));

                cdp.ClickTabAsync("interview").GetAwaiter().GetResult();
                cdp.ReplaceTextAsync("#participant-name-input", "虛構乙").GetAwaiter().GetResult();
                cdp.SelectAsync("#participant-role-select", "Victim").GetAwaiter().GetResult();
                cdp.ClickAsync("#btn-add-participant").GetAwaiter().GetResult();
                cdp.WaitForAsync("document.getElementById('participant-list').textContent.includes('虛構乙')",
                    "加入被害人", TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
                checks.Add(Check("加入問句對象", "虛構乙／Victim"));

                cdp.ClickTabAsync("legal-analysis").GetAwaiter().GetResult();
                string targetId = cdp.EvalTextAsync(
                    "(() => { const s=document.getElementById('offline-research-target'); const o=[...s.options].find(o=>o.textContent.includes('虛構乙')); return o ? o.value : ''; })()")
                    .GetAwaiter().GetResult();
                if (targetId.Length == 0) throw new InvalidOperationException("離線研究對象選單沒有虛構乙。");
                cdp.SelectAsync("#offline-research-target", targetId).GetAwaiter().GetResult();
                cdp.ClickAsync("#btn-offline-research").GetAwaiter().GetResult();
                cdp.WaitForAsync("document.getElementById('offline-research-status').textContent.includes('離線研究已保存')",
                    "正式桌面命令產生離線研究", TimeSpan.FromSeconds(60)).GetAwaiter().GetResult();
                string status = cdp.TextAsync("#offline-research-status").GetAwaiter().GetResult();
                runId = Regex.Match(status, "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}").Value;
                if (runId.Length == 0) throw new InvalidOperationException($"無法從狀態讀取 runId：{status}");
                evidence["runId"] = runId;
                evidence["runStatusText"] = status;
                checks.Add(Check("正式入口產生研究", status));

                cdp.WaitForAsync("document.getElementById('analysis-runs-container').textContent.includes('離線法源：')",
                    "顯示保存法源", TimeSpan.FromSeconds(40)).GetAwaiter().GetResult();
                string analysisText = cdp.TextAsync("#analysis-runs-container").GetAwaiter().GetResult();
                Require(analysisText.Contains("支持：", StringComparison.Ordinal) &&
                        analysisText.Contains("反對：", StringComparison.Ordinal) &&
                        analysisText.Contains("待查證", StringComparison.Ordinal),
                    "分析未顯示支持、反對與待查缺口");
                checks.Add(Check("顯示候選要件正反事證缺口與法源", analysisText));

                cdp.ClickTabAsync("interview").GetAwaiter().GetResult();
                string questionText = cdp.TextAsync("#qa-container").GetAwaiter().GetResult();
                Require(questionText.Contains("要件：", StringComparison.Ordinal) &&
                        questionText.Contains("法源：", StringComparison.Ordinal) &&
                        questionText.Contains("草稿", StringComparison.Ordinal),
                    "問句未顯示要件、法源與人工 Draft");
                evidence["questionTextBeforeReopen"] = questionText;
                checks.Add(Check("問句草稿與依據", questionText));

                cdp.ClickTabAsync("legal-analysis").GetAwaiter().GetResult();
                cdp.ReplaceTextAsync("#evidence-id-input", "E1").GetAwaiter().GetResult();
                cdp.SelectAsync("#evidence-kind-select", "Withdrawn").GetAwaiter().GetResult();
                cdp.SelectAsync("#evidence-element-select", "FRAUD_DECEPTION").GetAwaiter().GetResult();
                cdp.ClickAsync("#btn-add-evidence-event").GetAwaiter().GetResult();
                cdp.WaitForAsync("document.getElementById('evidence-event-status').textContent.includes('已追加事件')",
                    "追加證據撤回事件", TimeSpan.FromSeconds(40)).GetAwaiter().GetResult();
                cdp.WaitForAsync("document.getElementById('analysis-runs-container').textContent.includes('STALE')",
                    "證據撤回使關聯分析 STALE", TimeSpan.FromSeconds(40)).GetAwaiter().GetResult();
                evidence["evidenceEventText"] = cdp.TextAsync("#evidence-event-list").GetAwaiter().GetResult();
                Require(evidence["evidenceEventText"]!.ToString()!.Contains("EVIDENCE_WITHDRAWN:E1", StringComparison.Ordinal),
                    "證據事件歷史未記錄撤回原因");
                checks.Add(Check("證據撤回事件與局部分析 STALE", evidence["evidenceEventText"]));
                cdp.ClickTabAsync("interview").GetAwaiter().GetResult();
                cdp.WaitForAsync("document.getElementById('qa-container').textContent.includes('已過期')",
                    "證據撤回使關聯問句 STALE", TimeSpan.FromSeconds(40)).GetAwaiter().GetResult();
                checks.Add(Check("證據撤回使關聯問句 STALE", cdp.TextAsync("#qa-container").GetAwaiter().GetResult()));
            }
            finally
            {
                Program.CloseCleanly(proc);
            }

            int reopenPort = Phase3E2E.FreePort();
            var proc2 = Phase3E2E.StartDesktop(desktopExe, dataDirectory, reopenPort);
            try
            {
                using var cdp2 = CdpClient.AttachAsync(reopenPort, TimeSpan.FromSeconds(120)).GetAwaiter().GetResult();
                Phase3E2E.WaitForAppReadyAsync(cdp2).GetAwaiter().GetResult();
                cdp2.ClickTabAsync("legal-analysis").GetAwaiter().GetResult();
                cdp2.WaitForAsync("document.getElementById('analysis-runs-container').textContent.includes('離線法源：')",
                    "重開讀回離線法源", TimeSpan.FromSeconds(60)).GetAwaiter().GetResult();
                string reopenedAnalysis = cdp2.TextAsync("#analysis-runs-container").GetAwaiter().GetResult();
                evidence["analysisTextAfterReopen"] = reopenedAnalysis;
                checks.Add(Check("重開讀回分析與法源", reopenedAnalysis));

                var stored = ReadStoredEvidence(dataDirectory, runId!);
                evidence["sqlite"] = stored;
                Require(stored.LegalConclusion == "WITHHELD" && stored.QuestionCount > 0 && stored.MetaCount == stored.QuestionCount,
                    "SQLite 的分析、法律結論或問句 metadata 不符");
                checks.Add(Check("SQLite 分析問句與 metadata", stored));

                cdp2.ClickTabAsync("case-data").GetAwaiter().GetResult();
                cdp2.ReplaceTextAsync("#source-text", Source2).GetAwaiter().GetResult();
                cdp2.ClickAsync("#btn-append-source").GetAwaiter().GetResult();
                cdp2.WaitForAsync("document.getElementById('sources-list').textContent.includes('借據與催款紀錄')",
                    "追加第二個來源", TimeSpan.FromSeconds(40)).GetAwaiter().GetResult();
                cdp2.ClickTabAsync("legal-analysis").GetAwaiter().GetResult();
                cdp2.WaitForAsync("document.getElementById('analysis-runs-container').textContent.includes('STALE')",
                    "原分析標為 STALE", TimeSpan.FromSeconds(40)).GetAwaiter().GetResult();
                checks.Add(Check("原分析 STALE", cdp2.TextAsync("#analysis-runs-container").GetAwaiter().GetResult()));

                cdp2.ClickTabAsync("interview").GetAwaiter().GetResult();
                cdp2.WaitForAsync("document.getElementById('qa-container').textContent.includes('已過期')",
                    "關聯問句標為已過期", TimeSpan.FromSeconds(40)).GetAwaiter().GetResult();
                checks.Add(Check("關聯問句 STALE", cdp2.TextAsync("#qa-container").GetAwaiter().GetResult()));
            }
            finally
            {
                Program.CloseCleanly(proc2);
            }

            evidence["status"] = "PASS";
        }
        catch (Exception ex)
        {
            evidence["error"] = ex.ToString();
        }

        evidence["finishedAtUtc"] = DateTimeOffset.UtcNow.ToString("O");
        string? directory = Path.GetDirectoryName(evidencePath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        File.WriteAllText(evidencePath, JsonSerializer.Serialize(evidence, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"RESULT: {evidence["status"]}");
        Console.WriteLine($"EVIDENCE: {evidencePath}");
        return evidence["status"] is "PASS" ? 0 : 1;
    }

    private static Dictionary<string, object?> Check(string name, object? detail) =>
        new() { ["name"] = name, ["status"] = "PASS", ["detail"] = detail };

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static StoredEvidence ReadStoredEvidence(string dataDirectory, string runId)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(dataDirectory, "development.sqlite3"),
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        connection.Open();
        using var run = connection.CreateCommand();
        run.CommandText = "SELECT raw_json, source_revision FROM analysis_run WHERE run_id = $id";
        run.Parameters.AddWithValue("$id", runId);
        using var reader = run.ExecuteReader();
        if (!reader.Read()) throw new InvalidOperationException("SQLite 找不到桌面產生的 runId。");
        string raw = reader.GetString(0);
        long revision = reader.GetInt64(1);
        reader.Close();
        using var document = JsonDocument.Parse(raw);
        string conclusion = document.RootElement.GetProperty("draft").GetProperty("legalConclusion").GetString()!;
        if (!document.RootElement.TryGetProperty("sources", out var sources) || sources.GetArrayLength() == 0)
            throw new InvalidOperationException("保存 run 缺少法源解析。");
        return new StoredEvidence(
            conclusion,
            revision,
            sources.GetArrayLength(),
            Scalar(connection, "SELECT COUNT(*) FROM question"),
            Scalar(connection, "SELECT COUNT(*) FROM question_meta"));
    }

    private static int Scalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt32(command.ExecuteScalar());
    }
}

internal sealed record StoredEvidence(
    string LegalConclusion,
    long SourceRevision,
    int SourceCount,
    int QuestionCount,
    int MetaCount);
