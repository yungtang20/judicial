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
                cdp.WaitForAsync($"selectedCase && selectedCase.caseId === {System.Text.Json.JsonSerializer.Serialize(caseId)}",
                    "前端案件選定完成", TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
                cdp.WaitForAsync("document.getElementById('toast-message').textContent === '已建立新案件'",
                    "建案流程完成", TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();

                cdp.ClickTabAsync("case-data").GetAwaiter().GetResult();
                cdp.ReplaceTextAsync("#source-text", Source1).GetAwaiter().GetResult();
                evidence["sourceInputBeforeAppend"] = cdp.TextAsync("#source-text").GetAwaiter().GetResult();
                cdp.ClickAsync("#btn-append-source").GetAwaiter().GetResult();
                try
                {
                    cdp.WaitForAsync("document.getElementById('toast-message').textContent !== '已建立新案件'",
                        "案情保存命令回應", TimeSpan.FromSeconds(20)).GetAwaiter().GetResult();
                }
                catch
                {
                    evidence["pageTitleAfterAppend"] = cdp.TextAsync("title").GetAwaiter().GetResult();
                    evidence["caseDisplayAfterAppend"] = cdp.TextAsync("#case-display-name").GetAwaiter().GetResult();
                    evidence["selectedCaseAfterAppend"] = cdp.EvalTextAsync("JSON.stringify(selectedCase)").GetAwaiter().GetResult();
                    evidence["appendButtonAfterAppend"] = cdp.EvalTextAsync(
                        "document.getElementById('btn-append-source').outerHTML").GetAwaiter().GetResult();
                    if (JsonDocument.Parse(evidence["selectedCaseAfterAppend"]!.ToString()!).RootElement.GetProperty("revision").GetInt64() != 0)
                        throw;
                    evidence["appendFallbackUsed"] = true;
                    cdp.EvaluateAsync("document.getElementById('btn-append-source').click()").GetAwaiter().GetResult();
                    cdp.WaitForAsync("selectedCase && selectedCase.revision > 0",
                        "案情保存重試完成", TimeSpan.FromSeconds(60)).GetAwaiter().GetResult();
                }
                evidence["sourceListAfterAppend"] = cdp.TextAsync("#sources-list").GetAwaiter().GetResult();
                evidence["toastAfterAppend"] = cdp.TextAsync("#toast-message").GetAwaiter().GetResult();
                evidence["pageTitleAfterAppend"] = cdp.TextAsync("title").GetAwaiter().GetResult();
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
                cdp.WaitForAsync("researchCandidates.length > 0 && document.getElementById('offline-research-candidate').options.length > 1",
                    "載入研究候選目錄", TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
                string targetId = cdp.EvalTextAsync(
                    "(() => { const s=document.getElementById('offline-research-target'); const o=[...s.options].find(o=>o.textContent.includes('虛構乙')); return o ? o.value : ''; })()")
                    .GetAwaiter().GetResult();
                if (targetId.Length == 0) throw new InvalidOperationException("離線研究對象選單沒有虛構乙。");
                cdp.SelectAsync("#offline-research-target", targetId).GetAwaiter().GetResult();
                cdp.ReplaceTextAsync("#behavior-date-input", "2025-01-02").GetAwaiter().GetResult();
                cdp.ReplaceTextAsync("#procedure-date-input", "2026-12-05").GetAwaiter().GetResult();
                cdp.SelectAsync("#offline-research-candidate", "FRAUD_TAKING").GetAwaiter().GetResult();
                cdp.ClickAsync("input[name=\"factElementIds\"][value=\"FRAUD_INTENT\"]").GetAwaiter().GetResult();
                cdp.ClickAsync("input[name=\"factElementIds\"][value=\"FRAUD_CAUSATION\"]").GetAwaiter().GetResult();
                cdp.ClickAsync("input[name=\"evidenceElementIds\"][value=\"FRAUD_INTENT\"]").GetAwaiter().GetResult();
                string candidateOptionCount = cdp.EvalTextAsync(
                    "String(document.getElementById('offline-research-candidate').options.length)").GetAwaiter().GetResult();
                string expectedCandidateOptions = cdp.EvalTextAsync(
                    "String(researchCandidates.length + 1)").GetAwaiter().GetResult();
                Require(candidateOptionCount == expectedCandidateOptions && int.Parse(candidateOptionCount) >= 2,
                    $"候選清單數量不符:{candidateOptionCount}/{expectedCandidateOptions}");
                evidence["candidateOptionCount"] = candidateOptionCount;
                using var monitor = new ExternalNetworkMonitor(proc.Id);
                monitor.EnsureReadyAsync().GetAwaiter().GetResult();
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
                Require(!analysisText.Contains("殺人", StringComparison.Ordinal) &&
                        !analysisText.Contains("毒品", StringComparison.Ordinal),
                    "分析混入了與所選候選無關的罪名");
                checks.Add(Check("顯示候選要件正反事證缺口與法源", analysisText));
                JsonElement screenshot = cdp.SendAsync("Page.captureScreenshot", new { format = "png" }).GetAwaiter().GetResult();
                string screenshotPath = evidencePath + ".png";
                File.WriteAllBytes(screenshotPath, Convert.FromBase64String(screenshot.GetProperty("data").GetString()!));
                evidence["screenshot"] = screenshotPath;
                cdp.SelectAsync("#evidence-run", runId).GetAwaiter().GetResult();
                cdp.ReplaceTextAsync("#evidence-id", "E1").GetAwaiter().GetResult();
                cdp.ClickAsync("#btn-evidence-assess").GetAwaiter().GetResult();
                try
                {
                    cdp.WaitForAsync("document.getElementById('evidence-assessment-status').textContent.includes('待重算：要件')",
                        "顯示證據待重算範圍", TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
                }
                catch
                {
                    evidence["evidenceAssessmentStatus"] = cdp.TextAsync("#evidence-assessment-status").GetAwaiter().GetResult();
                    throw;
                }
                string assessmentStatus = cdp.TextAsync("#evidence-assessment-status").GetAwaiter().GetResult();
                evidence["evidenceAssessmentStatus"] = assessmentStatus;
                Require(assessmentStatus.Contains("FRAUD_TAKING", StringComparison.Ordinal), "失效評估未指出所選候選");
                Require(assessmentStatus.Contains("已保存", StringComparison.Ordinal), "失效評估未顯示事件保存");
                string evidenceEventId = Regex.Match(assessmentStatus, "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}").Value;
                Require(evidenceEventId.Length > 0 && evidenceEventId != runId, "失效評估未顯示獨立事件 ID");
                evidence["evidenceEventId"] = evidenceEventId;
                checks.Add(Check("證據失效評估顯示待重算範圍與事件 ID", assessmentStatus));
                cdp.ClickAsync("#btn-procedure-review").GetAwaiter().GetResult();
                cdp.WaitForAsync("document.getElementById('procedure-review-result').textContent.includes('RESEARCH_ONLY')",
                    "顯示程序檢查結果", TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
                string procedureResult = cdp.TextAsync("#procedure-review-result").GetAwaiter().GetResult();
                Require(procedureResult.Contains("HUMAN_REVIEW_REQUIRED", StringComparison.Ordinal) && procedureResult.Contains("checkpoints", StringComparison.Ordinal),
                    "程序檢查未回傳人工審查與檢查點");
                evidence["procedureReviewResult"] = procedureResult;
                checks.Add(Check("程序檢查顯示研究檢查點", procedureResult));
                cdp.ClickAsync("#btn-police-powers-review").GetAwaiter().GetResult();
                cdp.WaitForAsync("document.getElementById('police-powers-review-result').textContent.includes('RESEARCH_ONLY')",
                    "顯示警權篩檢結果", TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
                string policeResult = cdp.TextAsync("#police-powers-review-result").GetAwaiter().GetResult();
                Require(policeResult.Contains("HUMAN_REVIEW_REQUIRED", StringComparison.Ordinal) && policeResult.Contains("checks", StringComparison.Ordinal),
                    "警權篩檢未回傳人工審查與檢查項目");
                evidence["policePowersReviewResult"] = policeResult;
                checks.Add(Check("警權篩檢顯示研究檢查項目", policeResult));

                cdp.ClickTabAsync("interview").GetAwaiter().GetResult();
                string questionText = cdp.TextAsync("#qa-container").GetAwaiter().GetResult();
                Require(questionText.Contains("要件：", StringComparison.Ordinal) &&
                        questionText.Contains("法源：", StringComparison.Ordinal) &&
                        questionText.Contains("草稿", StringComparison.Ordinal),
                    "問句未顯示要件、法源與人工 Draft");
                evidence["questionTextBeforeReopen"] = questionText;
                checks.Add(Check("問句草稿與依據", questionText));
                ExternalNetworkObservation observation = monitor.StopAsync().GetAwaiter().GetResult();
                evidence["externalNetworkObservation"] = observation;
                Require(observation.SampleCount > 0 && observation.SampleErrors == 0 && observation.RemoteConnections.Count == 0,
                    $"離線研究監測到外部連線或監測失敗:{observation}");
                checks.Add(Check("Desktop PID 無非 loopback TCP 觀察", observation));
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
                Require(stored.RuleVersion == "offline-candidate-research-v3" && stored.CompletionStatus == "Complete" &&
                        stored.OfflineQuestionCount == stored.QuestionCount && stored.OfflineCandidateCount > 0 && stored.AiOperationCount == 0,
                    "離線完成狀態、generation_kind 或 AI operation 稽核不符");
                Require(stored.EventDateStatus == "PROVIDED" && stored.ProcedureDateStatus == "PROVIDED",
                    $"Desktop 時間未保存:{stored.EventDateStatus}/{stored.ProcedureDateStatus}");
                Require(stored.EvidenceEventCount == 1 && stored.EvidenceEventId == evidence["evidenceEventId"]!.ToString() &&
                        stored.EvidenceEventRunId == runId && stored.EvidenceId == "E1",
                    "SQLite 證據事件與 UI 事件 ID／run／證據不符");
                Require(stored.MatchedElementCounts.TryGetValue("FRAUD_TAKING", out int takingMatches) && takingMatches == 2 &&
                        stored.MatchedElementCounts.TryGetValue("FRAUD_BENEFIT", out int benefitMatches) && benefitMatches == 2,
                    "匹配數不是來自使用者勾選的兩個事實要件");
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
        run.CommandText = "SELECT raw_json, source_revision, rule_version, completion_status FROM analysis_run WHERE run_id = $id";
        run.Parameters.AddWithValue("$id", runId);
        using var reader = run.ExecuteReader();
        if (!reader.Read()) throw new InvalidOperationException("SQLite 找不到桌面產生的 runId。");
        string raw = reader.GetString(0);
        long revision = reader.GetInt64(1);
        string ruleVersion = reader.GetString(2);
        string completionStatus = reader.GetString(3);
        reader.Close();
        using var document = JsonDocument.Parse(raw);
        string conclusion = document.RootElement.GetProperty("draft").GetProperty("legalConclusion").GetString()!;
        if (!document.RootElement.TryGetProperty("sources", out var sources) || sources.GetArrayLength() == 0)
            throw new InvalidOperationException("保存 run 缺少法源解析。");
        JsonElement temporal = document.RootElement.GetProperty("draft").GetProperty("temporal");
        JsonElement selectedCandidates = document.RootElement.GetProperty("selection").GetProperty("candidates");
        string[] candidateIds = selectedCandidates.EnumerateArray()
            .Select(candidate => candidate.GetProperty("candidateId").GetString()!).ToArray();
        Dictionary<string, int> matchedCounts = selectedCandidates.EnumerateArray().ToDictionary(
            candidate => candidate.GetProperty("candidateId").GetString()!,
            candidate => candidate.GetProperty("matchedElementIds").GetArrayLength());
        using var evidenceEvent = connection.CreateCommand();
        evidenceEvent.CommandText = "SELECT id, run_id, evidence_id FROM evidence_event";
        using var eventReader = evidenceEvent.ExecuteReader();
        string storedEventId = eventReader.Read() ? eventReader.GetString(0) : "";
        string storedEventRunId = storedEventId.Length > 0 && !eventReader.IsDBNull(1) ? eventReader.GetString(1) : "";
        string storedEvidenceId = storedEventId.Length > 0 ? eventReader.GetString(2) : "";
        eventReader.Close();
        return new StoredEvidence(
            conclusion,
            revision,
            ruleVersion,
            completionStatus,
            sources.GetArrayLength(),
            Scalar(connection, "SELECT COUNT(*) FROM question"),
            Scalar(connection, "SELECT COUNT(*) FROM question_meta"),
            Scalar(connection, "SELECT COUNT(*) FROM question WHERE generation_kind = 'OfflineResearch'"),
            Scalar(connection, "SELECT COUNT(*) FROM candidate_offense WHERE generation_kind = 'OfflineResearch'"),
            Scalar(connection, "SELECT COUNT(*) FROM ai_operation"),
            Scalar(connection, "SELECT COUNT(*) FROM evidence_event"),
            storedEventId,
            storedEventRunId,
            storedEvidenceId,
            temporal.GetProperty("eventDateStatus").GetString()!,
            temporal.GetProperty("procedureDateStatus").GetString()!,
            candidateIds,
            matchedCounts);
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
    string RuleVersion,
    string CompletionStatus,
    int SourceCount,
    int QuestionCount,
    int MetaCount,
    int OfflineQuestionCount,
    int OfflineCandidateCount,
    int AiOperationCount,
    int EvidenceEventCount,
    string EvidenceEventId,
    string EvidenceEventRunId,
    string EvidenceId,
    string EventDateStatus,
    string ProcedureDateStatus,
    IReadOnlyList<string> CandidateIds,
    IReadOnlyDictionary<string, int> MatchedElementCounts);
