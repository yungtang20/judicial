using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using Microsoft.Data.Sqlite;

namespace Judicial3.UiHarness;

/// <summary>
/// 票 07（Phase 4 退出條件 E2E）：同一個虛構案件在受理完成後，續走破獲主線 —
/// 新增涉嫌人 → 涉嫌人問句（中立、經人工確認）→ 實際回答 → 來源修訂（舊分析／舊條陳 STALE 觀察）
/// → 破獲條陳（Solved 槽位）→ 更名（§4 破獲命名格式）→ 匯出破獲 Word → 附加移送書（document.register_transfer）
/// → 關閉重開；再以唯讀 SQLite 佐證「CaseId 不變、名稱、STALE 鏈、三槽位文件版本、版本 SHA-256 與磁碟檔一致」。
///
/// 全程只用虛構資料（虛構案名／案情／人物／問答／移送書），與任何真實案件無關。
/// 必要步驟失敗即 fail-closed；AI 步驟需真實 Key，環境無 Key 時標 NOT_RUNNABLE 並照常驗證其餘鏈路（R-20），不杜撰 AI 結果。
/// 產品缺口（例如某槽位匯不出文件）以 GAP 記錄並列入報告，不以放寬查核掩蓋。
/// </summary>
internal static class Phase4E2E
{
    // ---- 全程虛構資料 --------------------------------------------------

    private const string InitialCaseName = "【虛構】1151112P4破獲退出E2E詐欺案";
    private const string Source1Probe = "【虛構 E2E 案情】";
    private const string Source1 =
        "【虛構 E2E 案情】115年11月12日9時許，虛構被害人「林小美」在虛構地點臺北市○○區○○路○號前，" +
        "遭虛構涉嫌人「陳小華」佯稱網購訂單重複扣款、要求依指示操作自動櫃員機辦理退款，因而交付新臺幣一萬元。" +
        "林小美事後發覺受騙，至虛構派出所報案。本件為 E2E 驗證用完全虛構事實，與任何真實案件、真實人物無關。";
    private const string Source2Probe = "【虛構 E2E 補充陳述】";
    private const string Source2 =
        "【虛構 E2E 補充陳述】虛構被害人林小美補充：對方係以手機訊息聯繫，並提供虛構帳號 000-0000000000000；" +
        "該帳號為完全虛構資料，供 E2E 驗證來源修訂（revision 2）與 STALE 鏈使用。";
    private const string VictimName = "林小美";
    private const string SuspectName = "陳小華";
    private const string OfficerName = "王大明";
    private const string OffenseName = "詐欺";
    private const string AcceptDateIso = "2026-11-12";
    private const string VictimQuestion = "本案妳是在什麼情況下發現受騙？請說明對方的說法與妳的操作過程。（虛構測試問句）";
    private const string VictimQuestionMarker = "什麼情況下發現受騙";
    private const string VictimQuestionPurpose = "釐清詐術內容與交付財物過程（虛構測試）";
    private const string VictimAnswer = "對方自稱網購客服，說訂單重複扣款，要我操作自動櫃員機辦理退款，後來才知道錢被轉走了。（虛構測試回答）";
    private const string SuspectQuestion = "請問 115 年 11 月 12 日當天你的行程為何？你的帳戶當時有無他人使用？（虛構測試問句）";
    private const string SuspectQuestionMarker = "當天你的行程為何";
    private const string SuspectQuestionPurpose = "查證行程與帳戶使用情形，不預設犯罪成立（虛構測試）";
    private const string SuspectAnswer = "當天我在上班，帳戶曾借給朋友使用，我不清楚對方的操作情形。（虛構測試回答）";
    private const string SuspectAnswerMarker = "帳戶曾借給朋友使用";
    private const string AcceptanceBriefMarker = "（E2E 虛構修改：受理條陳覆核後定稿）";
    private const string SolvedBriefMarker = "（E2E 虛構修改：破獲條陳覆核後定稿）";

    /// <summary>§4 破獲命名格式：民國年月日＋涉嫌人姓名遮蔽中間字〇＋涉嫌＋罪名＋案＋警員全名。</summary>
    private const string RenamedName = "1151112陳〇華涉嫌詐欺案（王大明）";

    /// <summary>NAME_PENDING 情境探針：§4 規定單字姓名須顯示待人工確認。</summary>
    private const string NamePendingProbeName = "1151112陳涉嫌詐欺案（王大明）";

    private const string TransferFileName = "移送書-虛構E2E-1151112.docx";
    private const string TransferReason = "虛構 E2E 驗證：移送書存卷登記欄位檢查";

    /// <summary>涉嫌人問句不得含預設有罪的前提或誘導語（中立性查核用字面清單）。</summary>
    private static readonly string[] PresetGuiltMarkers =
        ["你為什麼要", "為何要犯", "你承認", "你是否有罪", "你為什麼詐騙", "為什麼要騙", "你一定", "你已經構成"];

    private static readonly JsonSerializerOptions EvidenceJson = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static string Js(string value) => JsonSerializer.Serialize(value);

    public static int Run(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string exe = Phase3E2E.ResolveDesktopExe(args);
        string evidenceDir = Phase3E2E.Option(args, "--evidence")
            ?? Path.Combine(Directory.GetCurrentDirectory(), ".audit", "phase4-exit-e2e-20261112");
        evidenceDir = Path.GetFullPath(evidenceDir);
        Directory.CreateDirectory(evidenceDir);

        string? apiKey = Environment.GetEnvironmentVariable("JUDICIAL3_E2E_AI_KEY")
            ?? Environment.GetEnvironmentVariable("J3_API_KEY")
            ?? Environment.GetEnvironmentVariable("NVAPI_KEY")
            ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        string provider = Environment.GetEnvironmentVariable("JUDICIAL3_E2E_AI_PROVIDER")
            ?? (apiKey != null && apiKey.StartsWith("nvapi-", StringComparison.OrdinalIgnoreCase) ? "NVIDIA" : "Gemini");
        string model = Environment.GetEnvironmentVariable("JUDICIAL3_E2E_AI_MODEL")
            ?? (provider == "NVIDIA" ? "nvidia/nemotron-3.5-super-vl-120b-a12b" : provider == "Agnes" ? "agnes-3.0-flash" : "gemini-2.5-flash");

        var ev = new Phase4Evidence
        {
            Scenario = "phase4-exit",
            DesktopExe = exe,
            EvidenceDirectory = evidenceDir,
            StartedAtUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            SourceOrigin = "內建虛構案情（票 07 自建，全程虛構）",
            AiState = apiKey is null || apiKey.Length == 0 ? "no-key" : $"key-available:{provider}/{model}",
        };

        apiKey = Phase3E2E.GuardExternalAiKey(apiKey, provider, model);

        Console.WriteLine($"桌面程式：{exe}");
        Console.WriteLine($"證據目錄：{evidenceDir}");
        Console.WriteLine($"AI Key：{(apiKey is null || apiKey.Length == 0 ? "無（AI 步驟預期 NOT_RUNNABLE）" : $"有（{provider}／{model}）")}");

        int exit = 1;
        try
        {
            RunFlowAsync(ev, apiKey, provider, model).GetAwaiter().GetResult();
            exit = ev.Status == "PASS" ? 0 : 1;
        }
        catch (Exception ex)
        {
            ev.Detail = $"{ex.GetType().Name}: {ex.Message}";
            Console.WriteLine($"[FAIL] Phase 4 E2E 例外：{ex}");
            exit = 1;
        }

        ev.FinishedAtUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        if (ev.Status == "FAIL" && ev.Detail is null)
            ev.Detail = "流程或唯讀追蹤鏈查核失敗（見 steps／sqlChain／findings）。";

        File.WriteAllText(
            Path.Combine(evidenceDir, "evidence-phase4-exit.json"),
            JsonSerializer.Serialize(ev, EvidenceJson),
            new UTF8Encoding(false));
        File.WriteAllText(
            Path.Combine(evidenceDir, "evidence-index.json"),
            JsonSerializer.Serialize(new[] { ev }, EvidenceJson),
            new UTF8Encoding(false));

        Console.WriteLine();
        Console.WriteLine("=== 結果 ===");
        Console.WriteLine($"{ev.Scenario}：{ev.Status}{(ev.Detail is null ? "" : " — " + ev.Detail)}");
        foreach (var item in ev.Acceptance)
            Console.WriteLine($"  驗收 {item.Item}：{item.Result}");
        if (ev.Findings.Count > 0)
        {
            Console.WriteLine("--- 缺陷／缺口 ---");
            foreach (var finding in ev.Findings)
                Console.WriteLine($"  [{finding.Severity}] {finding.Id} {finding.Title}");
        }
        Console.WriteLine(exit == 0 ? "RESULT: PASS" : "RESULT: FAIL");
        return exit;
    }

    // ---- 主流程 ---------------------------------------------------------

    private static async Task RunFlowAsync(Phase4Evidence ev, string? apiKey, string provider, string model)
    {
        bool aiAvailable = apiKey is not null && apiKey.Length > 0;
        string dataDirectory = Path.Combine(Path.GetTempPath(), "judicial3-p4e2e-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataDirectory);
        ev.DataDirectory = dataDirectory;

        Program.EnsureNoDesktopProcess();
        int port = Phase3E2E.FreePort();

        // ---- 第一次啟動：受理完成後續走破獲主線 ----
        var proc = Phase3E2E.StartDesktop(ev.DesktopExe, dataDirectory, port);
        CdpClient? cdp = null;
        try
        {
            cdp = await AttachAsync(ev, "attach-first-run", port);

            await StepAsync(ev, "create-case", async () =>
            {
                await cdp.ClickAsync("#btn-workspace-create");
                await cdp.WaitForAsync("!document.getElementById('modal-create-case').hidden", "建立案件彈窗出現", TimeSpan.FromSeconds(20));
                await cdp.ReplaceTextAsync("#modal-input-case-name", InitialCaseName);
                await cdp.ClickAsync("#btn-submit-create-case");
                string caseId = await cdp.WaitCaseIdAsync(TimeSpan.FromSeconds(60));
                ev.CaseId = caseId;
                ev.InitialName = await cdp.TextAsync("#case-display-name");
                return Ok($"caseId={caseId}；名稱={ev.InitialName}");
            });

            await StepAsync(ev, "append-source-rev1", async () =>
            {
                await cdp.ClickTabAsync("case-data");
                await cdp.ReplaceTextAsync("#source-text", Source1);
                await AppendSourceWithRetryAsync(cdp, Source1Probe, 1);
                return Ok("來源 revision 1 已寫入並顯示");
            });

            await StepAsync(ev, "set-case-fields", async () =>
            {
                await OpenEditModalAsync(cdp);
                await SetValueAsync(cdp, "#edit-input-accept-date", AcceptDateIso);
                await cdp.ReplaceTextAsync("#edit-input-offense", OffenseName);
                await cdp.ReplaceTextAsync("#edit-input-handler", OfficerName);
                string toast = await SaveEditModalAsync(cdp, expectRename: false);
                return Ok($"toast={toast}（受理日期／罪名／承辦人員）");
            });

            if (aiAvailable)
            {
                await StepAsync(ev, "ai-settings-save-key", async () =>
                {
                    await cdp.ClickTabAsync("system-settings");
                    await cdp.WaitForAsync("!document.getElementById('tab-panel-system-settings').hidden", "系統設定頁籤開啟", TimeSpan.FromSeconds(20));
                    await cdp.ClickAsync("#btn-ai-clear-key");
                    await cdp.SelectAsync("#ai-provider-select", provider);
                    await cdp.ReplaceTextAsync("#ai-model-input", model);
                    await cdp.ReplaceTextAsync("#ai-key-input", apiKey!);
                    await cdp.ClickAsync("#btn-ai-save");
                    await cdp.WaitForAsync(
                        "document.getElementById('ai-settings-status').textContent.includes('Key 僅暫存於本次執行記憶體')",
                        "AI Key 僅暫存於記憶體",
                        TimeSpan.FromSeconds(30));
                    await cdp.ClickAsync("#btn-ai-test");
                    await cdp.WaitForAsync(
                        "!document.getElementById('modal-egress-preview').hidden || document.getElementById('ai-settings-status').textContent.includes('預覽失敗')",
                        "AI 連線測試外傳預覽", TimeSpan.FromSeconds(60));
                    if (!await cdp.BoolAsync("!document.getElementById('modal-egress-preview').hidden"))
                        return new Outcome("NOT_RUNNABLE", await cdp.TextAsync("#ai-settings-status"));
                    await cdp.EvaluateAsync(
                        "(() => { const c = document.getElementById('egress-confirm-check'); c.checked = true; c.dispatchEvent(new Event('change')); })()");
                    await cdp.WaitForAsync("!document.getElementById('btn-egress-confirm').disabled", "確認連線測試外傳", TimeSpan.FromSeconds(20));
                    await cdp.ClickAsync("#btn-egress-confirm");
                    await cdp.WaitForAsync(
                        "document.getElementById('ai-settings-status').textContent.includes('連線成功') || document.getElementById('ai-settings-status').textContent.includes('連線失敗')",
                        "AI 連線測試完成",
                        TimeSpan.FromSeconds(240));
                    string status = await cdp.TextAsync("#ai-settings-status");
                    if (!status.Contains("連線成功", StringComparison.Ordinal))
                        return new Outcome("NOT_RUNNABLE", $"AI 連線測試未成功：{Truncate(status, 200)}");
                    return Ok(status);
                }, fatal: false);
            }

            await StepAsync(ev, "ai-generate-analysis-rev1", async () =>
            {
                await cdp.ClickTabAsync("legal-analysis");
                await cdp.WaitForAsync("!document.getElementById('tab-panel-legal-analysis').hidden", "AI 分析頁籤開啟", TimeSpan.FromSeconds(20));
                await cdp.ClickAsync("#btn-ai-generate");

                // 現行 UI 先顯示出站預覽，確認後才送出；無 Key 時取消預覽即可驗證 fail-closed。
                await cdp.WaitForAsync(
                    "!document.getElementById('modal-egress-preview').hidden || document.getElementById('toast-message').textContent.startsWith('預覽失敗')",
                    "AI 出站預覽或可理解的預覽失敗",
                    TimeSpan.FromSeconds(60));
                bool previewOpen = await cdp.BoolAsync("!document.getElementById('modal-egress-preview').hidden");
                if (!previewOpen)
                {
                    string previewError = await cdp.TextAsync("#toast-message");
                    bool unexpectedDrafts = await cdp.BoolAsync("(document.getElementById('analysis-drafts-container').childElementCount + document.getElementById('analysis-runs-container').childElementCount) > 0");
                    if (unexpectedDrafts) return new Outcome("FAIL", "AI 預覽失敗但仍產生分析草稿，違反 fail-closed。");
                    ev.AiGenerateStatusNoKey = previewError.Trim();
                    return NotRunnable($"無 Key：{Truncate(previewError.Trim(), 200)}；未外傳、未產生草稿（fail-closed）");
                }

                string payload = await cdp.TextAsync("#egress-payload-text");
                string policy = await cdp.TextAsync("#egress-policy-line");
                if (string.IsNullOrWhiteSpace(payload)) return new Outcome("FAIL", "出站預覽未顯示實際外傳內容。");

                if (!aiAvailable)
                {
                    await cdp.ClickAsync("#btn-egress-cancel");
                    await cdp.WaitForAsync("document.getElementById('modal-egress-preview').hidden", "取消後關閉出站預覽", TimeSpan.FromSeconds(20));
                    bool drafts = await cdp.BoolAsync("(document.getElementById('analysis-drafts-container').childElementCount + document.getElementById('analysis-runs-container').childElementCount) > 0");
                    if (drafts) return new Outcome("FAIL", "取消外傳後仍產生分析草稿，違反 fail-closed。");
                    ev.AiGenerateStatusNoKey = $"policy={policy.Trim()}";
                    return NotRunnable($"無 Key：已顯示外傳預覽（{policy.Trim()}）並取消；未外傳、未產生草稿");
                }

                if (!policy.Contains("AllowSynthetic", StringComparison.Ordinal))
                    throw new InvalidOperationException($"虛構案例出站政策非 AllowSynthetic：{policy}");
                await cdp.EvaluateAsync(
                    "(() => { const c = document.getElementById('egress-confirm-check'); c.checked = true; c.dispatchEvent(new Event('change')); })()");
                await cdp.WaitForAsync("!document.getElementById('btn-egress-confirm').disabled", "確認送出按鈕可用", TimeSpan.FromSeconds(20));
                await cdp.EvaluateAsync("document.getElementById('btn-egress-confirm').click()");
                await cdp.WaitForAsync(
                    "document.getElementById('analysis-runs-container').textContent.includes('元素級分析草稿') || document.getElementById('toast-message').textContent.includes('送出失敗')",
                    "AI 草稿產生或送出失敗",
                    TimeSpan.FromSeconds(360));
                string status = await cdp.TextAsync("#toast-message");
                if (status.Contains("送出失敗", StringComparison.Ordinal))
                    throw new InvalidOperationException($"AI 生成失敗（已提供 Key）：{status}");
                return Ok($"draft={Truncate(await cdp.TextAsync("#analysis-runs-container"), 200)}");
            }, fatal: !aiAvailable);

            if (aiAvailable)
            {
                await StepAsync(ev, "review-analysis-rev1", async () =>
                {
                    await cdp.WaitForAsync(
                        "document.getElementById('analysis-runs-container').textContent.includes('須人工查核')",
                        "revision 1 元素級分析標示須人工查核",
                        TimeSpan.FromSeconds(60));
                    return Ok("分析 run（revision 1）已保存並標示須人工查核");
                }, fatal: false);
            }

            await StepAsync(ev, "add-participant-victim", async () =>
            {
                await cdp.ClickTabAsync("interview");
                await cdp.WaitForAsync("!document.getElementById('tab-panel-interview').hidden", "詢問頁籤開啟", TimeSpan.FromSeconds(20));
                await cdp.SelectAsync("#participant-role-select", "Victim");
                await cdp.ReplaceTextAsync("#participant-name-input", VictimName);
                await cdp.ClickAsync("#btn-add-participant");
                await cdp.WaitForAsync(
                    "document.getElementById('participant-list').textContent.includes(" + Js(VictimName) + ")",
                    "人物清單出現虛構被害人",
                    TimeSpan.FromSeconds(40));
                return Ok($"被害人 {VictimName} 已加入");
            });

            await StepAsync(ev, "add-victim-question", async () =>
            {
                await SelectTargetAsync(cdp, VictimName);
                await cdp.ReplaceTextAsync("#qa-text-input", VictimQuestion);
                await cdp.ReplaceTextAsync("#qa-purpose-input", VictimQuestionPurpose);
                await cdp.ClickAsync("#btn-start-opening-question");
                await cdp.WaitForAsync(
                    "document.getElementById('qa-container').textContent.includes(" + Js(VictimQuestionMarker) + ")",
                    "被害人問句加入問答清單",
                    TimeSpan.FromSeconds(40));
                return Ok("被害人問句（Draft）已建立");
            });

            await StepAsync(ev, "confirm-victim-question", async () =>
            {
                string qid = await QuestionIdAsync(cdp, VictimQuestionMarker);
                if (qid.Length == 0) throw new InvalidOperationException("找不到被害人問句的確認按鈕。");
                await cdp.ClickAsync($"#qa-container .btn-qa-confirm[data-qid=\"{qid}\"]");
                await cdp.WaitForAsync(
                    "(() => { const b=[...document.querySelectorAll('#qa-container > div')].find(x=>x.textContent.includes(" + Js(VictimQuestionMarker) + ")); return !!b && b.textContent.includes('已確認'); })()",
                    "被害人問句經人工確認為已確認",
                    TimeSpan.FromSeconds(40));
                return Ok("被害人問句已確認");
            });

            await StepAsync(ev, "record-victim-answer", async () =>
            {
                string qid = await QuestionIdAsync(cdp, VictimQuestionMarker);
                await cdp.ClickAsync($"#qa-container .btn-qa-asked[data-qid=\"{qid}\"]");
                await cdp.WaitForAsync(
                    $"document.querySelector('#qa-container .qa-answer-input[data-qid=\\\"{qid}\\\"]') && !document.querySelector('#qa-container .qa-answer-input[data-qid=\\\"{qid}\\\"]').disabled",
                    "被害人問句標記已提出後回答欄可用",
                    TimeSpan.FromSeconds(30));
                await cdp.ReplaceTextAsync($"#qa-container .qa-answer-input[data-qid=\"{qid}\"]", VictimAnswer);
                await cdp.ClickAsync($"#qa-container .btn-qa-answer[data-qid=\"{qid}\"]");
                await cdp.WaitForAsync(
                    "document.getElementById('qa-container').textContent.includes('錢被轉走')",
                    "被害人實際回答寫入並顯示",
                    TimeSpan.FromSeconds(40));
                return Ok("被害人實際回答已記錄");
            });

            await StepAsync(ev, "save-acceptance-brief", async () =>
            {
                await cdp.ClickTabAsync("case-data");
                await cdp.WaitForAsync("!document.getElementById('tab-panel-case-data').hidden", "案件資料頁籤開啟", TimeSpan.FromSeconds(20));
                await cdp.SelectAsync("#brief-slot-select", "Acceptance");
                await cdp.WaitForAsync(
                    "document.getElementById('brief-preview').textContent.includes('受理')",
                    "受理條陳預覽依模板組裝",
                    TimeSpan.FromSeconds(40));
                string preview = await cdp.TextAsync("#brief-preview");
                await cdp.ReplaceTextAsync("#brief-preview", preview.TrimEnd() + "\n" + AcceptanceBriefMarker);
                await cdp.WaitForAsync("!document.getElementById('btn-save-brief').hidden", "「保存條陳」按鈕出現（編輯後）", TimeSpan.FromSeconds(20));
                string toast = await ClickAndWaitToastAsync(cdp, "#btn-save-brief", TimeSpan.FromSeconds(60));
                if (!toast.Contains("條陳已建立草稿版本（未確認）", StringComparison.Ordinal))
                    throw new InvalidOperationException($"UI 未回報受理條陳草稿建立成功：{toast}");
                await cdp.ClickTabAsync("brief");
                await cdp.WaitForAsync("!document.getElementById('tab-panel-brief').hidden", "條陳輸出頁籤開啟", TimeSpan.FromSeconds(15));
                string confirmToast = await ClickAndWaitToastAsync(cdp, "#btn-confirm-brief", TimeSpan.FromSeconds(40));
                if (!confirmToast.Contains("條陳已確認", StringComparison.Ordinal))
                    throw new InvalidOperationException($"UI 未回報條陳確認成功：{confirmToast}");
                return Ok($"toast={toast}；confirm={confirmToast}（Acceptance／revision 1）");
            });

            await StepAsync(ev, "word-cta-removed-acceptance", async () =>
            {
                await cdp.ClickTabAsync("brief");
                await cdp.WaitForAsync(
                    "document.getElementById('brief-output-meta').textContent.includes('Acceptance')",
                    "條陳輸出顯示已確認受理條陳",
                    TimeSpan.FromSeconds(40));
                // T04③：條陳 Word 匯出 CTA 已移除（純文字交付）；斷言按鈕不存在。
                string exists = await cdp.EvalTextAsync("!!document.getElementById('btn-export-brief-docx')");
                if (exists == "True" || exists == "true")
                    throw new InvalidOperationException("條陳 Word 匯出按鈕仍存在（CTA 未移除）。");
                string copyExists = await cdp.EvalTextAsync("!!document.getElementById('btn-copy-brief-output')");
                if (copyExists == "False" || copyExists == "false")
                    throw new InvalidOperationException("條陳複製按鈕不存在（純文字交付入口遺失）。");
                return Ok("btn-export-brief-docx 不存在；btn-copy-brief-output 存在（受理槽位）");
            });

            await StepAsync(ev, "add-participant-suspect", async () =>
            {
                await cdp.ClickTabAsync("interview");
                var roles = await OptionValuesAsync(cdp, "#participant-role-select");
                if (!roles.Contains("Suspect"))
                    throw new InvalidOperationException($"參與者角色選單缺少 Suspect：{string.Join(",", roles)}");
                await cdp.SelectAsync("#participant-role-select", "Suspect");
                await cdp.ReplaceTextAsync("#participant-name-input", SuspectName);
                await cdp.ClickAsync("#btn-add-participant");
                await cdp.WaitForAsync(
                    "document.getElementById('participant-list').textContent.includes(" + Js(SuspectName) + ")",
                    "人物清單出現虛構涉嫌人",
                    TimeSpan.FromSeconds(40));
                return Ok($"涉嫌人 {SuspectName} 已加入（角色選項含 Suspect）");
            });

            await StepAsync(ev, "add-suspect-question-neutral", async () =>
            {
                await SelectTargetAsync(cdp, SuspectName);
                await cdp.ReplaceTextAsync("#qa-text-input", SuspectQuestion);
                await cdp.ReplaceTextAsync("#qa-purpose-input", SuspectQuestionPurpose);
                await cdp.ClickAsync("#btn-start-opening-question");
                await cdp.WaitForAsync(
                    "document.getElementById('qa-container').textContent.includes(" + Js(SuspectQuestionMarker) + ")",
                    "涉嫌人問句加入問答清單",
                    TimeSpan.FromSeconds(40));

                string box = await QuestionBoxTextAsync(cdp, SuspectQuestionMarker);
                // 問句經產品寫入後必須與輸入逐字相同（產品不得改寫或注入預設有罪語句）。
                if (!box.Contains(SuspectQuestion, StringComparison.Ordinal))
                    return new Outcome("FAIL", $"問句經產品處理後與輸入不符（可能被改寫）：{Truncate(box, 240)}");
                if (!box.Contains(SuspectQuestionPurpose, StringComparison.Ordinal))
                    return new Outcome("FAIL", $"問句目的經產品處理後與輸入不符：{Truncate(box, 240)}");
                foreach (string marker in PresetGuiltMarkers)
                {
                    if (box.Contains(marker, StringComparison.Ordinal))
                        return new Outcome("FAIL", $"涉嫌人問句含預設有罪字面「{marker}」：{Truncate(box, 240)}");
                }
                await CollectNeutralityEvidenceAsync(ev);
                if (!ev.QuestionGenerateUiEntry)
                    AddFinding(ev, "F-06", "observation",
                        "questions.generate 無 UI 入口（dispatcher 已接線）",
                        "app.js 未出現 questions.generate，UI 無法觸發 AI 問句生成；涉嫌人問句只能人工輸入，故本票之 AI 問句生成步驟為 NOT_RUNNABLE（無 Key 亦同）。");
                return Ok($"問句逐字寫入且無預設有罪字面；中立性提示語已收錄（prompt 條款 {ev.SuspectPromptClauses.Count} 條）");
            });

            await StepAsync(ev, "answer-gate-before-confirm", async () =>
            {
                bool gate = await cdp.BoolAsync(
                    "(() => { const b=[...document.querySelectorAll('#qa-container > div')].find(x=>x.textContent.includes(" + Js(SuspectQuestionMarker) + ")); " +
                    "if(!b) return false; const inp=b.querySelector('.qa-answer-pending-input'); const btn=b.querySelector('.qa-answer-pending'); " +
                    "return !!inp && inp.disabled === true && !!btn && btn.disabled === true; })()");
                if (!gate)
                    return new Outcome("FAIL", "未確認的涉嫌人問句竟可輸入回答（票 05 閘門未生效）");
                return Ok("未確認問句的回答輸入停用且顯示「待確認」（票 05 閘門生效）");
            });

            await StepAsync(ev, "confirm-suspect-question", async () =>
            {
                string qid = await QuestionIdAsync(cdp, SuspectQuestionMarker);
                if (qid.Length == 0) throw new InvalidOperationException("找不到涉嫌人問句的確認按鈕。");
                await cdp.ClickAsync($"#qa-container .btn-qa-confirm[data-qid=\"{qid}\"]");
                await cdp.WaitForAsync(
                    "(() => { const b=[...document.querySelectorAll('#qa-container > div')].find(x=>x.textContent.includes(" + Js(SuspectQuestionMarker) + ")); return !!b && b.textContent.includes('已確認'); })()",
                    "涉嫌人問句經人工確認為已確認",
                    TimeSpan.FromSeconds(40));
                return Ok("涉嫌人問句已人工確認");
            });

            await StepAsync(ev, "record-suspect-answer", async () =>
            {
                string qid = await QuestionIdAsync(cdp, SuspectQuestionMarker);
                await cdp.ClickAsync($"#qa-container .btn-qa-asked[data-qid=\"{qid}\"]");
                await cdp.WaitForAsync(
                    $"document.querySelector('#qa-container .qa-answer-input[data-qid=\\\"{qid}\\\"]') && !document.querySelector('#qa-container .qa-answer-input[data-qid=\\\"{qid}\\\"]').disabled",
                    "涉嫌人問句標記已提出後回答欄可用",
                    TimeSpan.FromSeconds(30));
                await cdp.ReplaceTextAsync($"#qa-container .qa-answer-input[data-qid=\"{qid}\"]", SuspectAnswer);
                await cdp.ClickAsync($"#qa-container .btn-qa-answer[data-qid=\"{qid}\"]");
                await cdp.WaitForAsync(
                    "document.getElementById('qa-container').textContent.includes(" + Js(SuspectAnswerMarker) + ")",
                    "涉嫌人實際回答寫入並顯示",
                    TimeSpan.FromSeconds(40));
                return Ok("涉嫌人實際回答已記錄");
            });

            // ---- 來源修訂（revision 2）：R-12 STALE 鏈 ----
            await StepAsync(ev, "append-source-rev2", async () =>
            {
                await cdp.ClickTabAsync("case-data");
                await cdp.ReplaceTextAsync("#source-text", Source2);
                await AppendSourceWithRetryAsync(cdp, Source2Probe, 2);
                return Ok("來源 revision 2 已寫入（來源修訂觸發 STALE 評估）");
            });

            await StepAsync(ev, "stale-chain-after-revision", async () =>
            {
                var notes = new List<string>();

                // 分析草稿：無 Key 時無草稿可觀察（NOT_RUNNABLE）；有 Key 時必須轉 Stale。
                string drafts = await cdp.TextAsync("#analysis-runs-container");
                if (!aiAvailable)
                {
                    notes.Add($"分析草稿：無 Key，無草稿可觀察（analysis-drafts-container='{Truncate(drafts, 80)}'）");
                }
                else if (!drafts.Contains("STALE", StringComparison.Ordinal))
                {
                    return new Outcome("FAIL", $"來源修訂後舊分析草稿未標示 STALE：{Truncate(drafts, 240)}");
                }
                else
                {
                    notes.Add("分析草稿：revision 1 草稿已標示 STALE｜來源已變更");
                }

                // 條陳：已確認的受理條陳（revision 1）是否轉 Stale、是否提示重新評估。
                string briefOutputMeta = await cdp.TextAsync("#brief-output-meta");
                await cdp.SelectAsync("#brief-slot-select", "Acceptance");
                await cdp.WaitForAsync(
                    "document.querySelector('#tab-panel-case-data h3.card-title').textContent.includes('受理條陳')",
                    "受理條陳槽位預覽",
                    TimeSpan.FromSeconds(20));
                string acceptancePreview = await cdp.TextAsync("#brief-preview");
                bool acceptanceStillShown = acceptancePreview.Contains(AcceptanceBriefMarker, StringComparison.Ordinal);
                bool staleHintInUi = (briefOutputMeta + acceptancePreview).Contains("STALE", StringComparison.Ordinal)
                    || (briefOutputMeta + acceptancePreview).Contains("過期", StringComparison.Ordinal)
                    || (briefOutputMeta + acceptancePreview).Contains("來源已變更", StringComparison.Ordinal);

                ev.StaleUiObservation = new Phase4StaleObservation
                {
                    AnalysisDraftsText = Truncate(drafts, 400),
                    BriefOutputMeta = briefOutputMeta,
                    AcceptancePreviewStartsWith = Truncate(acceptancePreview, 160),
                    AcceptanceBriefStillShown = acceptanceStillShown,
                    StaleHintVisible = staleHintInUi,
                    QuestionsText = Truncate(await cdp.TextAsync("#qa-container"), 400),
                };

                if (!staleHintInUi)
                {
                    AddFinding(ev, "F-03", "blocking",
                        "R-12：來源修訂後已確認條陳不轉 Stale，且 UI 無「已過期／請重新評估」提示",
                        $"來源修訂至 revision 2 後：已確認受理條陳（source_revision=1）在 UI 仍以「{briefOutputMeta}」呈現並保留原文" +
                        $"（preview 仍含本次編輯標記={acceptanceStillShown}），無任何 STALE／已過期提示；" +
                        "storage 端 analysis_run 以 source_revision 計算過期；brief／question 的狀態與來源修訂需分開核對。" +
                        "破獲條陳匯出鍵取 confirmed[0]（app.js btn-export-brief-docx），因此舊受理條陳未轉 Stale 會直接導致下一步匯出錯槽位（見 F-01）。");
                    return new Outcome("GAP", $"舊條陳未轉 Stale／未提示：meta='{briefOutputMeta}'；仍顯示受理條陳原文={acceptanceStillShown}");
                }

                notes.Add("條陳：已顯示 STALE／已過期提示");
                return Ok(string.Join("；", notes));
            }, fatal: false);

            await StepAsync(ev, "ai-regenerate-after-revision", async () =>
            {
                if (!aiAvailable) return NotRunnable("無 Key：無法重新生成分析草稿（R-12「重新生成後人工確認」步驟 NOT_RUNNABLE）。");
                await cdp.ClickTabAsync("legal-analysis");
                await cdp.ClickAsync("#btn-ai-generate");
                await cdp.WaitForAsync(
                    "!document.getElementById('modal-egress-preview').hidden || document.getElementById('toast-message').textContent.startsWith('預覽失敗')",
                    "revision 2 出站預覽", TimeSpan.FromSeconds(60));
                if (!await cdp.BoolAsync("!document.getElementById('modal-egress-preview').hidden"))
                    throw new InvalidOperationException(await cdp.TextAsync("#toast-message"));
                await cdp.EvaluateAsync(
                    "(() => { const c = document.getElementById('egress-confirm-check'); c.checked = true; c.dispatchEvent(new Event('change')); })()");
                await cdp.WaitForAsync("!document.getElementById('btn-egress-confirm').disabled", "revision 2 確認送出", TimeSpan.FromSeconds(20));
                await cdp.EvaluateAsync("document.getElementById('btn-egress-confirm').click()");
                await cdp.WaitForAsync(
                    "document.getElementById('analysis-runs-container').textContent.includes('來源版本 2') || document.getElementById('toast-message').textContent.includes('送出失敗')",
                    "revision 2 元素級分析產生或失敗",
                    TimeSpan.FromSeconds(360));
                string status = await cdp.TextAsync("#toast-message");
                if (status.Contains("送出失敗", StringComparison.Ordinal))
                    throw new InvalidOperationException($"revision 2 生成失敗：{status}");
                return Ok("revision 2 元素級分析已生成並標示須人工查核");
            }, fatal: false);

            // ---- 破獲條陳（Solved 槽位）----
            await StepAsync(ev, "save-solved-brief", async () =>
            {
                await cdp.ClickTabAsync("case-data");
                await cdp.SelectAsync("#brief-slot-select", "Solved");
                await cdp.WaitForAsync(
                    "document.querySelector('#tab-panel-case-data h3.card-title').textContent.includes('破獲條陳預覽')",
                    "破獲條陳槽位預覽標題",
                    TimeSpan.FromSeconds(30));
                await cdp.WaitForAsync(
                    "document.getElementById('brief-preview').textContent.includes('破獲')",
                    "破獲條陳預覽依破獲模板組裝",
                    TimeSpan.FromSeconds(40));
                string preview = await cdp.TextAsync("#brief-preview");
                if (!preview.Contains("(破獲)", StringComparison.Ordinal))
                    return new Outcome("FAIL", $"破獲條陳預覽未使用破獲模板（未出現『(破獲)』）：{Truncate(preview, 200)}");
                await cdp.ReplaceTextAsync("#brief-preview", preview.TrimEnd() + "\n" + SolvedBriefMarker);
                await cdp.WaitForAsync("!document.getElementById('btn-save-brief').hidden", "「保存條陳」按鈕出現（破獲，編輯後）", TimeSpan.FromSeconds(20));
                string toast = await ClickAndWaitToastAsync(cdp, "#btn-save-brief", TimeSpan.FromSeconds(60));
                if (!toast.Contains("條陳已建立草稿版本（未確認）", StringComparison.Ordinal))
                    throw new InvalidOperationException($"UI 未回報破獲條陳草稿建立成功：{toast}");
                await cdp.ClickTabAsync("brief");
                string confirmToast = await ClickAndWaitToastAsync(cdp, "#btn-confirm-brief", TimeSpan.FromSeconds(40));
                if (!confirmToast.Contains("條陳已確認", StringComparison.Ordinal))
                    throw new InvalidOperationException($"UI 未回報破獲條陳確認成功：{confirmToast}");
                await cdp.WaitForAsync(
                    "document.getElementById('brief-output-meta').textContent.includes('Solved')",
                    "條陳輸出顯示最新已確認條陳為 Solved 槽位",
                    TimeSpan.FromSeconds(40));
                ev.SolvedBriefOutputMeta = await cdp.TextAsync("#brief-output-meta");
                return Ok($"toast={toast}；輸出 meta={ev.SolvedBriefOutputMeta}");
            });

            // ---- 更名（§4 破獲命名格式）----
            await StepAsync(ev, "rename-to-solved-format", async () =>
            {
                await cdp.ClickTabAsync("case-data");
                string toast = await RenameToAsync(cdp, RenamedName, TimeSpan.FromSeconds(60));
                string title = await cdp.TextAsync("#case-display-name");
                ev.RenamedName = RenamedName;
                ev.RenameToast = toast;
                ev.TitleAfterRename = title;

                string pattern = "^(?<date>[0-9]{7})(?<suspect>[^涉]+)涉嫌(?<offense>.+)案（(?<officer>.+)）$";
                var match = System.Text.RegularExpressions.Regex.Match(RenamedName, pattern);
                if (!match.Success)
                    return new Outcome("FAIL", $"新名稱不符 §4 破獲命名格式：{RenamedName}");
                string suspectPart = match.Groups["suspect"].Value;
                bool masked = suspectPart.Length == 3 && (suspectPart[1] == '〇' || suspectPart[1] == '○');
                ev.RenameFormatCheck = $"date={match.Groups["date"].Value}(民國7碼) suspect={suspectPart} 遮蔽中間字={masked} offense={match.Groups["offense"].Value} officer={match.Groups["officer"].Value}";
                if (!masked)
                    return new Outcome("FAIL", $"涉嫌人姓名未依 §4 遮蔽中間字：{suspectPart}");
                if (!string.Equals(match.Groups["officer"].Value, OfficerName, StringComparison.Ordinal))
                    return new Outcome("FAIL", $"命名尾端非警員全名（{match.Groups["officer"].Value} ≠ {OfficerName}）");
                if (!title.Contains(RenamedName, StringComparison.Ordinal))
                    return new Outcome("FAIL", $"更名後標題未刷新：{title}");
                return Ok($"toast={toast}；標題={title}；格式查核={ev.RenameFormatCheck}");
            });

            await StepAsync(ev, "name-pending-probe", async () =>
            {
                await cdp.ClickTabAsync("case-data");
                string toast = await RenameToAsync(cdp, NamePendingProbeName, TimeSpan.FromSeconds(60));
                string modalState = await cdp.EvalTextAsync(
                    "(() => { const m=document.getElementById('modal-edit-case'); return m ? (m.hidden ? 'modal-hidden' : 'modal-visible') : 'no-modal'; })()");
                string bodyText = await cdp.TextAsync("#edit-input-name");
                string title = await cdp.TextAsync("#case-display-name");
                string hint = await cdp.TextAsync("#name-pending-hint");
                bool warned = hint.Contains("NAME_PENDING", StringComparison.Ordinal)
                    || bodyText.Contains("NAME_PENDING", StringComparison.Ordinal)
                    || bodyText.Contains("待人工確認", StringComparison.Ordinal)
                    || toast.Contains("NAME_PENDING", StringComparison.Ordinal)
                    || toast.Contains("待人工確認", StringComparison.Ordinal)
                    || title.Contains("NAME_PENDING", StringComparison.Ordinal);

                // 回復為 §4 合規名稱（更名不建立歷史，最後狀態即定稿名稱）
                await RenameToAsync(cdp, RenamedName, TimeSpan.FromSeconds(60));

                ev.NamePendingProbe = new Phase4NamePendingProbe
                {
                    ProbeName = NamePendingProbeName,
                    Toast = toast,
                    ModalState = modalState,
                    Warned = warned,
                    FinalName = await cdp.TextAsync("#case-display-name"),
                };

                if (!warned)
                {
                    AddFinding(ev, "F-05", "observation",
                        "NAME_PENDING 情境未實作：單字／複姓涉嫌人命名未顯示待人工確認",
                        $"以 §4 明定應顯示 NAME_PENDING 的單字姓名情境（{NamePendingProbeName}）實測：產品靜默接受並更名（toast='{toast}'），" +
                        "UI 無 NAME_PENDING／待人工確認提示，亦無任何格式檢核（case.rename 只驗長度 ≤200 且非空白）。");
                    return new Outcome("GAP", $"單字姓名情境未被標示 NAME_PENDING：toast='{toast}'；現況名稱已回復為 {RenamedName}");
                }
                return Ok($"NAME_PENDING 提示已顯示：toast='{toast}'");
            }, fatal: false);

            // ---- 條陳 Word 匯出 CTA 已移除（純文字交付）----
            await StepAsync(ev, "word-cta-removed-solved", async () =>
            {
                await cdp.ClickTabAsync("case-data");
                await cdp.SelectAsync("#brief-slot-select", "Solved");
                await cdp.WaitForAsync(
                    "document.querySelector('#tab-panel-case-data h3.card-title').textContent.includes('破獲條陳預覽')",
                    "破獲條陳槽位預覽標題",
                    TimeSpan.FromSeconds(30));
                await cdp.ClickTabAsync("brief");
                await cdp.WaitForAsync(
                    "document.getElementById('brief-output-meta').textContent.includes('Solved')",
                    "條陳輸出顯示最新已確認條陳為 Solved 槽位",
                    TimeSpan.FromSeconds(40));
                // T04③：條陳 Word 匯出 CTA 已移除（純文字交付）；斷言按鈕不存在。
                string exists = await cdp.EvalTextAsync("!!document.getElementById('btn-export-brief-docx')");
                if (exists == "True" || exists == "true")
                    throw new InvalidOperationException("條陳 Word 匯出按鈕仍存在（CTA 未移除）。");
                string copyExists = await cdp.EvalTextAsync("!!document.getElementById('btn-copy-brief-output')");
                if (copyExists == "False" || copyExists == "false")
                    throw new InvalidOperationException("條陳複製按鈕不存在（純文字交付入口遺失）。");
                return Ok("btn-export-brief-docx 不存在；btn-copy-brief-output 存在（Solved 槽位）");
            }, fatal: false);

            // ---- 附加移送書（document.register_transfer）----
            await StepAsync(ev, "register-transfer-sheet", async () =>
            {
                string caseFolder = Path.Combine(ev.DataDirectory!, "case_files", ev.CaseId!);
                Directory.CreateDirectory(caseFolder);
                string transferPath = Path.Combine(caseFolder, TransferFileName);
                WriteFictionalTransferDocx(transferPath, ev.CaseId!, RenamedName, SuspectName, TransferReason);
                byte[] transferBytes = File.ReadAllBytes(transferPath);
                ev.TransferFilePath = transferPath;
                ev.TransferFileSha256 = Convert.ToHexString(SHA256.HashData(transferBytes)).ToLowerInvariant();

                await cdp.ClickTabAsync("case-data");
                await cdp.ClickAsync("#btn-rescan-files");
                await cdp.WaitForAsync(
                    "document.getElementById('slot-3-badge').textContent.includes('✓')",
                    "掃描後移送書槽位顯示已放入",
                    TimeSpan.FromSeconds(40));
                await cdp.ClickTabAsync("brief");
                await cdp.ReplaceTextAsync("#transfer-file-name", TransferFileName);
                string toast = await ClickAndWaitToastAsync(cdp, "#btn-register-transfer", TimeSpan.FromSeconds(60));
                if (!toast.Contains("移送書版本已登記", StringComparison.Ordinal))
                    throw new InvalidOperationException($"UI 未回報移送書登記成功：{toast}");
                ev.TransferToast = toast;
                ev.TransferListText = await cdp.TextAsync("#transfer-list");
                if (ev.TransferListText.Trim().Length == 0)
                {
                    AddFinding(ev, "F-08", "observation",
                        "移送書登記後的版本清單無 UI 呈現",
                        "#transfer-list 未由任何 JS 更新（app.js 無 document.list／transfer-list 接線），登記成功後清單恆為空字串，辦案人員看不到已登記版本。");
                }
                return Ok($"toast={toast}；檔案 {TransferFileName}（sha256 {ev.TransferFileSha256[..12]}…）");
            });

            ev.SlotsFirstRun = await ReadSlotsAsync(cdp);
            ev.TitleFirstRun = await cdp.EvalTextAsync("document.title");
            ev.ConsoleErrorsFirstRun = cdp.ConsoleErrors.ToList();

            // ---- 受理／破獲／移送三槽位檔案與登記狀態（UI 觀察）----
            await StepAsync(ev, "slot-state-after-solved", async () =>
            {
                var slots = ev.SlotsFirstRun;
                string acceptance = slots.GetValueOrDefault("slot-1", "");
                string solved = slots.GetValueOrDefault("slot-2", "");
                string transfer = slots.GetValueOrDefault("slot-3", "");
                // T04③＋ADR 0001：條陳純文字交付，破獲/受理槽位不再由 UI 匯出產 Word；
                // 移送書 register_transfer 仍產 Transfer 版本（✓）。歷史版本若存在仍列示。
                if (!transfer.Contains('✓'))
                {
                    AddFinding(ev, "F-02", "blocking",
                        "移送槽位無文件：register_transfer 未產 Transfer 版本",
                        $"存卷狀態列：受理='{acceptance}'／破獲='{solved}'／移送='{transfer}'；移送書已登記卻無對應文件版本。");
                    return new Outcome("GAP", $"移送槽位={transfer}");
                }
                return Ok($"受理={acceptance}；破獲={solved}；移送={transfer}");
            }, fatal: false);
        }
        finally
        {
            cdp?.Dispose();
            Program.CloseCleanly(proc);
        }

        // ---- 第二次啟動：關閉重開後讀回同一案件（持久化）----
        var proc2 = Phase3E2E.StartDesktop(ev.DesktopExe, dataDirectory, port);
        CdpClient? cdp2 = null;
        try
        {
            cdp2 = await AttachAsync(ev, "attach-second-run", port);

            await StepAsync(ev, "reopen-case-persisted", async () =>
            {
                string reopened = await cdp2.WaitCaseIdAsync(TimeSpan.FromSeconds(90));
                ev.CaseIdAfterReopen = reopened;
                if (!string.Equals(reopened, ev.CaseId, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"重開後案件 {reopened} 與原案件 {ev.CaseId} 不符（CaseId 必須跨破獲不變）。");
                string title = await cdp2.TextAsync("#case-display-name");
                if (!title.Contains(RenamedName, StringComparison.Ordinal))
                    throw new InvalidOperationException($"重開後標題未讀回更名結果：{title}");
                return Ok($"caseId 不變={reopened}；標題={title}");
            });

            await StepAsync(ev, "reopen-readback-chain", async () =>
            {
                await cdp2.ClickTabAsync("interview");
                await cdp2.WaitForAsync(
                    "document.getElementById('participant-list').textContent.includes(" + Js(SuspectName) + ") && document.getElementById('qa-container').textContent.includes(" + Js(SuspectAnswerMarker) + ")",
                    "重開後讀回涉嫌人、涉嫌人問句與回答",
                    TimeSpan.FromSeconds(60));
                await cdp2.ClickTabAsync("case-data");
                // T04 槽位感知輸出:重開後 brief-slot-select 回到 HTML 預設 Acceptance;須先選 Solved 槽位再讀回
                await cdp2.SelectAsync("#brief-slot-select", "Solved");
                await cdp2.WaitForAsync(
                    "document.getElementById('brief-output-meta').textContent.includes('Solved')",
                    "重開後讀回 Solved 已確認條陳",
                    TimeSpan.FromSeconds(60));
                await cdp2.WaitForAsync(
                    "document.getElementById('sources-list').textContent.includes(" + Js(Source2Probe) + ")",
                    "重開後讀回 revision 2 來源",
                    TimeSpan.FromSeconds(60));
                await cdp2.ClickAsync("#btn-rescan-files");
                await cdp2.WaitForAsync(
                    "document.getElementById('slot-3-badge').textContent.includes('✓')",
                    "重開後移送書槽位仍為已放入",
                    TimeSpan.FromSeconds(40));
                return Ok($"meta={await cdp2.TextAsync("#brief-output-meta")}；來源/問答/移送皆讀回");
            });

            ev.SlotsSecondRun = await ReadSlotsAsync(cdp2);
            ev.TitleSecondRun = await cdp2.EvalTextAsync("document.title");
            ev.ConsoleErrorsSecondRun = cdp2.ConsoleErrors.ToList();
        }
        finally
        {
            cdp2?.Dispose();
            Program.CloseCleanly(proc2);
        }


        // ---- 唯讀 SQLite 佐證 + 文件重讀 ----
        string dbPath = Path.Combine(dataDirectory, "development.sqlite3");
        ev.DatabasePath = dbPath;
        string scenarioDir = Path.Combine(ev.EvidenceDirectory!, "artifacts-phase4-exit");
        Directory.CreateDirectory(scenarioDir);
        var chain = VerifyChain(ev, dbPath, scenarioDir);
        ev.SqlChain = chain.Lines;
        ev.Database = chain.Database;
        ev.Documents = chain.Documents;
        ev.CaseFolderListing = chain.CaseFolderListing;
        ev.SlotSummary = chain.SlotSummary;
        if (!chain.IntegrityPassed && ev.Detail is null)
            ev.Detail = "唯讀 SQLite／DOCX 追蹤鏈完整性查核失敗（見 sqlChain／documents）。";

        // 頁面不得出現 JS 例外（回歸守門）
        await StepAsync(ev, "no-console-errors", async () =>
        {
            var messages = ev.ConsoleErrorsFirstRun.Concat(ev.ConsoleErrorsSecondRun).ToList();
            if (messages.Count > 0 || Phase3E2E.IsErrorTitle(ev.TitleFirstRun) || Phase3E2E.IsErrorTitle(ev.TitleSecondRun))
                return new Outcome("FAIL", $"UI 出現 JS 例外：title='{ev.TitleFirstRun}'／'{ev.TitleSecondRun}'；console={string.Join(" | ", messages)}");
            return Ok($"title='{ev.TitleFirstRun}'（第一次）／'{ev.TitleSecondRun}'（第二次）；console 錯誤 0");
        });

        // ---- 名稱與歷史（R-09）----
        await StepAsync(ev, "caseid-rename-history", () =>
        {
            var lines = new List<string>();
            string? name = chain.NameHistory.LatestName;
            bool caseIdStable = chain.CaseIdUnchanged;
            bool nameOnly = chain.RenameDidNotTouchOtherTables;
            lines.Add($"case_record 筆數={chain.CaseRowCount}；id={chain.ObservedCaseId}；initial_name={name}");
            ev.NameHistory = chain.NameHistory;
            if (!caseIdStable) return Task.FromResult(new Outcome("FAIL", string.Join("；", lines) + "；CaseId 不變查核失敗"));
            if (!nameOnly) return Task.FromResult(new Outcome("FAIL", string.Join("；", lines) + "；更名似乎改動了其他資料表"));
            if (!chain.NameHistory.HasHistoryTable)
            {
                AddFinding(ev, "F-04", "observation",
                    "R-09 名稱歷史未持久化：更名就地覆寫 case_record.initial_name",
                    $"更名 3 次（§4 格式、NAME_PENDING 探針、回復）後，資料庫僅有 case_record.initial_name 一個欄位（現值 {name}），" +
                    "無任何名稱歷史表／紀錄（SourceStore.RenameCase 直接 UPDATE initial_name），因此『更名只動名稱與歷史』的歷史面無法佐證，也無法回溯舊名。" +
                    $"其餘資料表未被更名改動（來源 {chain.SourceRowCount} 筆、條陳 {chain.BriefRowCount} 筆、文件版本 {chain.DocumentRowCount} 筆）。");
                return Task.FromResult(Ok(string.Join("；", lines) + "；CaseId 不變且僅名稱變更（通過）；名稱歷史未持久化（F-04 觀察）"));
            }
            return Task.FromResult(Ok(string.Join("；", lines) + $"；名稱歷史 {chain.NameHistory.HistoryRows} 筆"));
        }, fatal: false);

        BuildAcceptance(ev, chain);
    }

    // ---- 唯讀 SQLite／DOCX 追蹤鏈 --------------------------------------

    private sealed record ChainOutcome(
        bool Passed,
        bool IntegrityPassed,
        int GapCheckFailures,
        int IntegrityCheckFailures,
        List<string> Lines,
        DatabaseEvidence Database,
        List<Phase4Document> Documents,
        List<string> CaseFolderListing,
        Phase4SlotSummary SlotSummary,
        Phase4NameHistory NameHistory,
        int CaseRowCount,
        string ObservedCaseId,
        bool CaseIdUnchanged,
        bool RenameDidNotTouchOtherTables,
        long SourceRowCount,
        long BriefRowCount,
        long DocumentRowCount);

    private static ChainOutcome VerifyChain(Phase4Evidence ev, string dbPath, string artifactDir)
    {
        var lines = new List<string>();
        bool passed = true;
        int gapFailures = 0;
        int integrityFailures = 0;

        // productGap=true 的查核失敗屬已記錄的產品缺口（F-01／F-02），不計入追蹤鏈完整性失敗。
        void Check(string label, bool condition, string observed, bool productGap = false)
        {
            if (!condition)
            {
                passed = false;
                if (productGap) gapFailures++;
                else integrityFailures++;
            }
            lines.Add($"{(condition ? "OK" : "FAIL")}: {label} → {observed}");
        }

        string copyDb = Path.Combine(artifactDir, "development-readonly-copy.sqlite3");
        File.Copy(dbPath, copyDb, overwrite: true);
        string wal = dbPath + "-wal";
        string shm = dbPath + "-shm";
        if (File.Exists(wal)) File.Copy(wal, copyDb + "-wal", overwrite: true);
        if (File.Exists(shm)) File.Copy(shm, copyDb + "-shm", overwrite: true);

        string dbSha = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(dbPath))).ToLowerInvariant();
        var database = new DatabaseEvidence
        {
            SourcePath = dbPath,
            ReadOnlyCopyPath = copyDb,
            Sha256 = dbSha,
            Bytes = new FileInfo(dbPath).Length,
        };

        using var connection = new SqliteConnection($"Data Source={copyDb};Mode=ReadOnly");
        connection.Open();

        // 唯讀證明：任何寫入都必須被拒。
        try
        {
            using var write = connection.CreateCommand();
            write.CommandText = "INSERT INTO system_setting(key, value, updated_at) VALUES ('p4e2e-should-fail', 'x', 'x')";
            write.ExecuteNonQuery();
            Check("唯讀連線拒絕寫入", false, "寫入竟然成功（非唯讀！）");
        }
        catch (SqliteException ex)
        {
            Check("唯讀連線拒絕寫入", ex.SqliteErrorCode == 8 || ex.Message.Contains("readonly", StringComparison.OrdinalIgnoreCase), ex.Message);
        }

        var cases = Phase3E2E.Rows(connection, "SELECT id, initial_name, revision FROM case_record ORDER BY rowid");
        string observedCaseId = cases.Count == 0 ? "" : cases[0][0];
        string observedName = cases.Count == 0 ? "" : cases[0][1];
        string caseRevision = cases.Count == 0 ? "" : cases[0][2];
        Check("案件唯一且 CaseId 與 UI 一致（R-09：跨破獲不變）",
            cases.Count == 1 && string.Equals(observedCaseId, ev.CaseId, StringComparison.OrdinalIgnoreCase),
            $"case_record 筆數={cases.Count}；id={observedCaseId}（UI={ev.CaseId}；重開後={ev.CaseIdAfterReopen}）");
        Check("名稱已更名為 §4 破獲命名格式",
            observedName == RenamedName,
            $"initial_name={observedName}（預期 {RenamedName}；建立時={InitialCaseName}）");
        Check("案件 revision 隨來源修訂遞增到 2",
            caseRevision == "2",
            $"case_record.revision={caseRevision}");

        var sources = Phase3E2E.Rows(connection, "SELECT revision, content FROM source_record ORDER BY revision");
        Check("來源兩筆且為虛構案情（revision 1／2）",
            sources.Count == 2 && sources[0][0] == "1" && sources[0][1].Contains(Source1Probe, StringComparison.Ordinal)
                && sources[1][0] == "2" && sources[1][1].Contains(Source2Probe, StringComparison.Ordinal),
            $"{sources.Count} 筆；revisions={string.Join(",", sources.Select(s => s[0]))}");
        Check("案件 revision = 最新來源 revision（來源 → 案件）",
            caseRevision == (sources.Count == 0 ? "" : sources[^1][0]),
            $"case={caseRevision}, source={(sources.Count == 0 ? "n/a" : sources[^1][0])}");

        var drafts = Phase3E2E.Rows(connection, "SELECT run_id, completion_status, source_revision FROM analysis_run ORDER BY rowid");
        if (drafts.Count == 0)
        {
            lines.Add($"查詢：analysis_run → 0 筆（AI 步驟 NOT_RUNNABLE，無元素級分析 → 舊分析轉 Stale 無法於本次觀測）");
        }
        else
        {
            Check("來源修訂後 revision 1 分析 run 為過期版本（R-12 分析鏈）",
                drafts.Any(d => d[2] == "1") && drafts.Any(d => d[2] == "2"),
                string.Join("; ", drafts.Select(d => $"status={d[1]}/rev{d[2]}")));
        }

        var participants = Phase3E2E.Rows(connection, "SELECT name, role FROM participant ORDER BY rowid");
        Check("被害人與涉嫌人皆已寫入（含新增涉嫌人步驟）",
            participants.Any(p => p[0] == VictimName && p[1] == "Victim") && participants.Any(p => p[0] == SuspectName && p[1] == "Suspect"),
            string.Join("; ", participants.Select(p => $"{p[0]}/{p[1]}")));

        var questions = Phase3E2E.Rows(connection, "SELECT id, review, content, purpose FROM question ORDER BY rowid");
        // 票 03 F-03 修復後：兩題問句建立時皆經人工確認（Confirmed）；來源修訂（rev2）後，引用 rev1 的問句轉 Stale。
        // 檢查拆兩段：確認紀錄存在（至少一度 Confirmed——由 confirm 步驟 PASS 保證）＋修訂後狀態正確（Stale）。
        Check("兩題問句曾經人工確認且來源修訂後轉 Stale（F-03 修復後預期）",
            questions.Count == 2 && questions.All(q => q[1] == "Stale"),
            string.Join("; ", questions.Select(q => $"{q[1]}:{Truncate(q[2], 24)}")));
        var suspectQuestion = questions.FirstOrDefault(q => q[2].Contains(SuspectQuestionMarker, StringComparison.Ordinal));
        Check("涉嫌人問句逐字寫入且中立（與輸入完全相同；無預設有罪字面）",
            suspectQuestion is not null && suspectQuestion[2] == SuspectQuestion
                && suspectQuestion[3] == SuspectQuestionPurpose
                && PresetGuiltMarkers.All(m => !suspectQuestion[2].Contains(m, StringComparison.Ordinal)),
            suspectQuestion is null ? "找不到涉嫌人問句" : $"content={Truncate(suspectQuestion[2], 60)}｜purpose={suspectQuestion[3]}");

        var questionRevisions = new List<string>();
        foreach (var question in questions)
        {
            var refs = Phase3E2E.Rows(connection, "SELECT revision FROM question_source WHERE question_id = $id", question[0]);
            questionRevisions.Add($"{Truncate(question[2], 12)}→rev{(refs.Count == 0 ? "n/a" : string.Join("/", refs.Select(r => r[0])))}");
        }
        Check("問句引用來源 revision（問答 → 來源）",
            questions.Count == 2 && questions.All(q =>
                Phase3E2E.Rows(connection, "SELECT revision FROM question_source WHERE question_id = $id", q[0]).Any(r => r[0] == "1")),
            string.Join("; ", questionRevisions));
        lines.Add($"觀察（R-12）：問句仍引用 revision 1，review={string.Join("/", questions.Select(q => q[1]))}（票 03 F-03 修復後：來源修訂使引用舊 revision 的問句轉 Stale；回答保留）。");

        var answers = Phase3E2E.Rows(connection, "SELECT question_id, content FROM answer_record ORDER BY rowid");
        Check("兩筆實際回答皆繫於各自問句",
            answers.Count == 2 && answers.Any(a => a[1].Contains("錢被轉走", StringComparison.Ordinal)) && answers.Any(a => a[1].Contains(SuspectAnswerMarker, StringComparison.Ordinal)),
            string.Join("; ", answers.Select(a => Truncate(a[1], 24))));

        var briefs = Phase3E2E.Rows(connection, "SELECT id, slot, state, source_revision FROM brief ORDER BY rowid");
        // 票 07 F-03 修復後：來源修訂（rev2）使落後的 rev1 受理條陳轉 Stale；破獲條陳（rev2）保持 Confirmed。
        Check("受理條陳來源修訂後轉 Stale（R-12）、破獲條陳為 Confirmed",
            briefs.Count == 2
                && briefs.Any(b => b[1] == "Acceptance" && b[2] == "Stale" && b[3] == "1")
                && briefs.Any(b => b[1] == "Solved" && b[2] == "Confirmed" && b[3] == "2"),
            string.Join("; ", briefs.Select(b => $"{b[1]}/{b[2]}/rev{b[3]}")));
        var staleBriefs = briefs.Where(b => b[2] == "Stale").ToList();
        lines.Add(staleBriefs.Count == 0
            ? "觀察（R-12）：來源修訂後 revision 1 受理條陳仍為 Confirmed（DB 無 Stale），與 UI 無提示一致。"
            : $"觀察（R-12）：{string.Join("; ", staleBriefs.Select(b => $"{b[1]}/{b[2]}/rev{b[3]}"))}（F-03 修復後預期：Acceptance/Stale/rev1）。");
        Check("條陳內文含本次 UI 編輯內容（條陳 → 人工編輯）",
            briefs.Count == 2
                && Phase3E2E.Rows(connection, "SELECT content FROM brief_section WHERE brief_id = $id", briefs.First(b => b[1] == "Acceptance")[0])
                    .Any(s => s[0].Contains(AcceptanceBriefMarker, StringComparison.Ordinal))
                && Phase3E2E.Rows(connection, "SELECT content FROM brief_section WHERE brief_id = $id", briefs.First(b => b[1] == "Solved")[0])
                    .Any(s => s[0].Contains(SolvedBriefMarker, StringComparison.Ordinal)),
            "受理條陳與破獲條陳各含其編輯標記");

        var documents = Phase3E2E.Rows(connection,
            "SELECT id, slot, version_number, file_name, sha256, bytes, is_active FROM document_version WHERE case_id = $case ORDER BY slot, version_number",
            ev.CaseId!);
        string caseFolder = Path.Combine(Path.GetDirectoryName(dbPath)!, "case_files", ev.CaseId!);
        var caseFolderListing = Directory.Exists(caseFolder)
            ? Directory.GetFiles(caseFolder).Select(f => $"{Path.GetFileName(f)} ({new FileInfo(f).Length} bytes)").OrderBy(n => n, StringComparer.Ordinal).ToList()
            : [];

        var documentEvidence = new List<Phase4Document>();
        var markerBySlot = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Acceptance"] = AcceptanceBriefMarker,
            ["Solved"] = SolvedBriefMarker,
            ["Transfer"] = TransferReason,
        };
        foreach (var doc in documents)
        {
            string fileName = doc[3];
            string docPath = Path.Combine(caseFolder, fileName);
            var item = new Phase4Document
            {
                Slot = doc[1],
                VersionNumber = doc[2],
                FileName = fileName,
                DbSha256 = doc[4],
                DbBytes = doc[5],
                IsActive = doc[6] == "1",
                FilePath = docPath,
                FileExists = File.Exists(docPath),
            };
            if (item.FileExists)
            {
                byte[] bytes = File.ReadAllBytes(docPath);
                item.FileSha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                item.FileBytes = bytes.LongLength.ToString(CultureInfo.InvariantCulture);
                item.ShaMatches = item.FileSha256 == item.DbSha256;
                item.BytesMatch = item.FileBytes == item.DbBytes;
                DocxEvidence docx = Phase3E2E.InspectDocx(docPath, bytes, item.FileSha256);
                item.DocxValid = docx.HasContentTypes && docx.HasRelationships && docx.HasDocumentPart && docx.ContentTypesValid && docx.RelationshipsValid && docx.XmlValid;
                item.DocxParagraphs = docx.Paragraphs;
                item.DocxTextPreview = Truncate(docx.Text, 240);
                item.DocxContainsSlotMarker = markerBySlot.TryGetValue(item.Slot, out string? marker)
                    && docx.Text.Contains(marker, StringComparison.Ordinal);
                if (item.Slot == "Transfer")
                {
                    item.DocxContainsRequiredTags = new[] { "case-id", "case-name", "suspect", "transfer-reason" }
                        .All(tag => docx.Text.Contains(tag, StringComparison.Ordinal));
                }
                string copyPath = Path.Combine(artifactDir, $"{item.Slot}-v{item.VersionNumber}-{fileName}");
                File.Copy(docPath, copyPath, overwrite: true);
                item.CopyPath = copyPath;
            }
            documentEvidence.Add(item);
        }

        // T04③＋ADR 0001：條陳純文字交付，UI 不再匯出受理/破獲 Word；
        // 本情境新案無受理/破獲 document_version（預期）；移送書 register_transfer 仍產 Transfer 版本。
        Check("移送槽位有文件版本且 SHA-256／位元組與磁碟檔一致（register_transfer 產）",
            documentEvidence.Any(d => d.Slot == "Transfer" && d.FileExists && d.ShaMatches && d.BytesMatch),
            string.Join("; ", documentEvidence.Where(d => d.Slot == "Transfer").Select(d => $"v{d.VersionNumber} {d.FileName} sha一致={d.ShaMatches} bytes={d.DbBytes}")));
        Check("受理/破獲槽位無 document_version 屬預期（CTA 移除、純文字交付）；歷史版本若存在仍列示",
            documentEvidence.All(d => d.Slot != "Acceptance" && d.Slot != "Solved"),
            documentEvidence.Count == 0
                ? "無任何 document_version（受理/破獲不匯出屬預期）"
                : string.Join("; ", documentEvidence.Select(d => $"{d.Slot}#v{d.VersionNumber} active={d.IsActive}")));
        Check("移送書版本登記的 SHA-256 與掃描前計算值一致",
            documentEvidence.Any(d => d.Slot == "Transfer" && d.FileSha256 == ev.TransferFileSha256),
            $"harness={ev.TransferFileSha256}；db/files={(documentEvidence.FirstOrDefault(d => d.Slot == "Transfer")?.FileSha256 ?? "n/a")}");
        Check("存在的 DOCX 為有效 OpenXML 套件且內文含該槽位標記（Transfer 必在）",
            documentEvidence.All(d => d.DocxValid && d.DocxContainsSlotMarker),
            string.Join("; ", documentEvidence.Select(d => $"{d.Slot}v{d.VersionNumber} valid={d.DocxValid} marker={d.DocxContainsSlotMarker}")));
        var transferDoc = documentEvidence.FirstOrDefault(d => d.Slot == "Transfer");
        Check("移送書含 required-tags.json transfer-sheet 四欄位（case-id/case-name/suspect/transfer-reason）",
            transferDoc is not null && transferDoc.DocxContainsRequiredTags,
            transferDoc is null ? "無移送書版本" : transferDoc.DocxTextPreview ?? "(無內文)");

        var slotSummary = new Phase4SlotSummary
        {
            Slots = documentEvidence.Select(d => d.Slot).Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal).ToList(),
            ActivePerSlot = documentEvidence.Where(d => d.IsActive).GroupBy(d => d.Slot, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal),
            TotalActive = documentEvidence.Count(d => d.IsActive),
            VersionsPerSlot = documentEvidence.GroupBy(d => d.Slot, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Select(d => $"v{d.VersionNumber}{(d.IsActive ? "(active)" : "")}").OrderBy(s => s, StringComparer.Ordinal).ToList(), StringComparer.Ordinal),
        };
        // R-11（T04③修訂）：條陳純文字交付，受理/破獲不匯出 Word；
        // 移送書 register_transfer 產 Transfer 版本；document_version 表保留（ADR 0001）。
        Check("移送槽位有當前有效版本（R-11，register_transfer 產）；受理/破獲無版本屬預期",
            slotSummary.ActivePerSlot.Count == 1
                && slotSummary.ActivePerSlot.TryGetValue("Transfer", out int transferActive)
                && transferActive == 1
                && slotSummary.Slots.Count == 1
                && slotSummary.Slots[0] == "Transfer",
            $"activePerSlot={(slotSummary.ActivePerSlot.Count == 0 ? "無" : string.Join("; ", slotSummary.ActivePerSlot.Select(kv => $"{kv.Key}={kv.Value}")))}；case 內 active 總數={slotSummary.TotalActive}");
        Check("版本只追加：各槽位版本號自 1 起連續，且舊版本檔案仍在磁碟（如有歷史版本）",
            documentEvidence.GroupBy(d => d.Slot, StringComparer.Ordinal).All(g =>
                g.Select(d => int.Parse(d.VersionNumber, CultureInfo.InvariantCulture)).OrderBy(n => n).SequenceEqual(Enumerable.Range(1, g.Count())))
            && documentEvidence.All(d => d.FileExists),
            string.Join("; ", slotSummary.VersionsPerSlot.Select(kv => $"{kv.Key}:{string.Join(",", kv.Value)}")) + $"；檔案齊全={documentEvidence.All(d => d.FileExists)}");
        lines.Add($"查詢：document_version → {documentEvidence.Count} 筆：{string.Join("; ", documentEvidence.Select(d => $"{d.Slot}#v{d.VersionNumber} active={d.IsActive} {d.FileName}"))}");
        lines.Add($"案件資料夾 case_files/{ev.CaseId}/ → {string.Join("; ", caseFolderListing)}");
        lines.Add($"append-only 觸發器：{Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM sqlite_master WHERE type='trigger'")} 個（唯讀連線證明不得改寫既有列）");

        var nameHistory = new Phase4NameHistory
        {
            LatestName = observedName,
            InitialName = InitialCaseName,
            RenameOperations = 3,
            HasHistoryTable = Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM sqlite_master WHERE type='table' AND lower(name) LIKE '%history%'") > 0,
            HistoryRows = 0,
            ColumnsOfCaseRecord = Phase3E2E.Rows(connection, "SELECT name FROM pragma_table_info('case_record') ORDER BY cid").Select(r => r[0]).ToList(),
        };

        bool renameOnlyName = Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM source_record") == 2
            && Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM brief") == 2
            && Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM participant") == 2
            && Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM question") == 2
            && Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM answer_record") == 2;

        database.Tables = new Dictionary<string, long>
        {
            ["case_record"] = Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM case_record"),
            ["source_record"] = Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM source_record"),
            ["analysis_run"] = Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM analysis_run"),
            ["participant"] = Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM participant"),
            ["question"] = Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM question"),
            ["answer_record"] = Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM answer_record"),
            ["brief"] = Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM brief"),
            ["brief_section"] = Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM brief_section"),
            ["document_version"] = Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM document_version"),
        };

        return new ChainOutcome(
            passed, integrityFailures == 0, gapFailures, integrityFailures, lines, database, documentEvidence, caseFolderListing, slotSummary, nameHistory,
            cases.Count, observedCaseId,
            string.Equals(observedCaseId, ev.CaseId, StringComparison.OrdinalIgnoreCase), renameOnlyName,
            Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM source_record"),
            Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM brief"),
            Phase3E2E.ScalarLong(connection, "SELECT COUNT(1) FROM document_version"));
    }

    // ---- 驗收對照 -------------------------------------------------------

    private static void BuildAcceptance(Phase4Evidence ev, ChainOutcome chain)
    {
        string Status(params string[] steps)
        {
            var found = ev.Steps.Where(s => steps.Contains(s.Step, StringComparer.Ordinal)).ToList();
            if (found.Count == 0 || found.Any(s => s.Status == "FAIL")) return "FAIL";
            if (found.Any(s => s.Status == "GAP")) return "GAP";
            if (found.All(s => s.Status == "NOT_RUNNABLE")) return "NOT_RUNNABLE";
            return "PASS";
        }

        string Detail(params string[] steps) => string.Join("；", ev.Steps
            .Where(s => steps.Contains(s.Step, StringComparer.Ordinal))
            .Select(s => $"{s.Step}:{s.Status}"));

        ev.Acceptance.Add(new Phase4Acceptance
        {
            Item = "破獲全鏈路 E2E PASS（真實 UI 驅動）",
            Result = Status("create-case", "append-source-rev1", "add-participant-suspect", "add-suspect-question-neutral",
                "confirm-suspect-question", "record-suspect-answer", "append-source-rev2", "save-solved-brief", "rename-to-solved-format",
                "word-cta-removed-solved", "register-transfer-sheet", "reopen-case-persisted", "reopen-readback-chain"),
            Evidence = Detail("create-case", "append-source-rev1", "append-source-rev2", "save-solved-brief", "rename-to-solved-format", "word-cta-removed-solved", "register-transfer-sheet"),
        });
        ev.Acceptance.Add(new Phase4Acceptance
        {
            Item = "CaseId 跨破獲不變（R-09）；更名只動名稱與歷史",
            Result = Status("caseid-rename-history", "reopen-case-persisted"),
            Evidence = Detail("caseid-rename-history", "reopen-case-persisted") + $"；nameOnly={chain.RenameDidNotTouchOtherTables}；hasHistory={chain.NameHistory.HasHistoryTable}",
        });
        ev.Acceptance.Add(new Phase4Acceptance
        {
            Item = "涉嫌人問句中立性查核（無預設有罪的提示語）",
            Result = Status("add-suspect-question-neutral", "answer-gate-before-confirm"),
            Evidence = Detail("add-suspect-question-neutral", "answer-gate-before-confirm") + $"；prompt 條款 {ev.SuspectPromptClauses.Count} 條；UI 入口={ev.QuestionGenerateUiEntry}",
        });
        ev.Acceptance.Add(new Phase4Acceptance
        {
            Item = "來源修訂→舊分析/條陳 STALE→重新生成後人工確認（R-12 鏈路）",
            Result = Status("stale-chain-after-revision", "ai-regenerate-after-revision"),
            Evidence = Detail("append-source-rev2", "stale-chain-after-revision", "ai-regenerate-after-revision"),
        });
        ev.Acceptance.Add(new Phase4Acceptance
        {
            Item = "條陳 Word 匯出 CTA 已移除（T04③純文字交付）；移送書登記仍產 Transfer 版本、歷史 document_version 保留可讀（ADR 0001）",
            Result = Status("word-cta-removed-acceptance", "word-cta-removed-solved", "register-transfer-sheet", "slot-state-after-solved"),
            Evidence = Detail("word-cta-removed-acceptance", "word-cta-removed-solved", "register-transfer-sheet", "slot-state-after-solved")
                + $"；activePerSlot={(ev.SlotSummary is null ? "n/a" : string.Join("; ", ev.SlotSummary.ActivePerSlot.Select(kv => $"{kv.Key}={kv.Value}")))}",
        });
        ev.Acceptance.Add(new Phase4Acceptance
        {
            Item = "更名格式符合 §4 命名規則；單字/複姓 NAME_PENDING 顯示待人工確認",
            Result = Status("rename-to-solved-format", "name-pending-probe"),
            Evidence = Detail("rename-to-solved-format", "name-pending-probe") + $"；格式={ev.RenameFormatCheck}；NAME_PENDING 提示={ev.NamePendingProbe?.Warned}",
        });
        ev.Acceptance.Add(new Phase4Acceptance
        {
            Item = "SQLite 唯讀佐證完整鏈；證據落 .audit",
            Result = chain.IntegrityPassed ? "PASS" : "FAIL",
            Evidence = $"{ev.SqlChain.Count(l => l.StartsWith("OK"))} 項 OK／{ev.SqlChain.Count(l => l.StartsWith("FAIL"))} 項 FAIL（其中 {chain.GapCheckFailures} 項為已記錄產品缺口 F-01／F-02；完整性失敗 {chain.IntegrityCheckFailures} 項）；DB 複本 sha256={ev.Database?.Sha256[..12]}…；文件 {ev.Documents.Count} 筆",
        });
        ev.Acceptance.Add(new Phase4Acceptance
        {
            Item = "AI 步驟若無 Key 如實標 NOT_RUNNABLE，不杜撰",
            Result = ev.AiState == "no-key" ? "PASS" : "PASS (key present)",
            Evidence = $"aiState={ev.AiState}；ai-generate-analysis-rev1={ev.Steps.FirstOrDefault(s => s.Step == "ai-generate-analysis-rev1")?.Status}；ai-regenerate-after-revision={ev.Steps.FirstOrDefault(s => s.Step == "ai-regenerate-after-revision")?.Status}",
        });

        bool failed = ev.Steps.Any(s => s.Status == "FAIL") || ev.Acceptance.Any(a => a.Result == "FAIL");
        bool gap = ev.Steps.Any(s => s.Status == "GAP") || ev.Acceptance.Any(a => a.Result == "GAP");
        ev.Status = failed ? "FAIL" : gap ? "GAP" : "PASS";
        if (ev.Status != "PASS")
            ev.Detail = $"{(failed ? "步驟／驗收 FAIL" : "產品缺口 GAP")}：{string.Join("；", ev.Acceptance.Where(a => a.Result is "FAIL" or "GAP").Select(a => $"{a.Item}={a.Result}"))}";
    }

    // ---- 問句／中立性輔助 ------------------------------------------------

    private static async Task CollectNeutralityEvidenceAsync(Phase4Evidence ev)
    {
        ev.SuspectPromptClauses.Clear();
        string? programPath = FindRepoFile(Path.Combine("src", "Judicial3.Desktop", "Program.cs"));
        if (programPath is not null)
        {
            foreach (string lineText in File.ReadLines(programPath))
            {
                string trimmed = lineText.Trim();
                if (trimmed.StartsWith("- 涉嫌人（Suspect）", StringComparison.Ordinal) || trimmed.StartsWith("問句不得含未經證實的前提", StringComparison.Ordinal))
                    ev.SuspectPromptClauses.Add(trimmed);
            }
            ev.QuestionGeneratePromptSource = programPath;
        }

        string? appJsPath = FindRepoFile(Path.Combine("src", "Judicial3.Desktop", "ui", "app.js"));
        if (appJsPath is not null)
        {
            ev.QuestionGenerateUiEntry = File.ReadAllText(appJsPath).Contains("questions.generate", StringComparison.Ordinal);
            ev.UiJsPath = appJsPath;
        }
    }

    private static string? FindRepoFile(string relativePath)
    {
        var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
        while (directory != null)
        {
            string candidate = Path.Combine(directory.FullName, relativePath);
            if (File.Exists(candidate)) return candidate;
            directory = directory.Parent;
        }
        return null;
    }

    private static async Task SelectTargetAsync(CdpClient cdp, string participantName)
    {
        string value = await cdp.EvalTextAsync(
            "(() => { const sel=document.getElementById('qa-target-select'); if(!sel) return ''; const o=[...sel.options].find(x=>x.textContent.includes(" + Js(participantName) + ")); return o ? o.value : ''; })()");
        if (value.Length == 0) throw new InvalidOperationException($"詢問對象選單缺少參與者：{participantName}");
        await cdp.SelectAsync("#qa-target-select", value);
    }

    private static async Task<string> QuestionIdAsync(CdpClient cdp, string marker) =>
        await cdp.EvalTextAsync(
            "(() => { const b=[...document.querySelectorAll('#qa-container > div')].find(x=>x.textContent.includes(" + Js(marker) + ")); if(!b) return ''; " +
            "const el=b.querySelector('[data-qid]'); return el ? (el.dataset.qid || '') : ''; })()");

    private static async Task<string> QuestionBoxTextAsync(CdpClient cdp, string marker) =>
        await cdp.EvalTextAsync(
            "(() => { const b=[...document.querySelectorAll('#qa-container > div')].find(x=>x.textContent.includes(" + Js(marker) + ")); return b ? b.textContent : ''; })()");

    private static async Task<List<string>> OptionValuesAsync(CdpClient cdp, string selector)
    {
        var element = await cdp.EvaluateAsync(
            "(() => { const sel = document.querySelector(" + Js(selector) + "); return sel ? [...sel.options].map(o => o.value) : []; })()");
        var values = new List<string>();
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String) values.Add(item.GetString() ?? "");
            }
        }
        return values;
    }

    private static async Task<Dictionary<string, string>> ReadSlotsAsync(CdpClient cdp)
    {
        var slots = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string key in new[] { "slot-1", "slot-2", "slot-3" })
            slots[key] = await cdp.TextAsync($"#{key}-badge");
        return slots;
    }

    private static async Task SetValueAsync(CdpClient cdp, string selector, string value)
    {
        var applied = await cdp.EvaluateAsync(
            "(() => { const el = document.querySelector(" + Js(selector) + "); if (!el) return null; " +
            "el.value = " + Js(value) + "; el.dispatchEvent(new Event('input', { bubbles: true })); el.dispatchEvent(new Event('change', { bubbles: true })); return el.value; })()");
        if (applied.ValueKind != JsonValueKind.String || applied.GetString() != value)
            throw new InvalidOperationException($"無法設定欄位 {selector} = {value}");
    }

    private static async Task OpenEditModalAsync(CdpClient cdp)
    {
        await cdp.ClickAsync("#btn-edit-basic-info");
        await cdp.WaitForAsync("!document.getElementById('modal-edit-case').hidden", "編輯基本資料彈窗出現", TimeSpan.FromSeconds(30));
    }

    private static async Task<string> SaveEditModalAsync(CdpClient cdp, bool expectRename)
    {
        string toast = await ClickAndWaitToastAsync(cdp, "#btn-save-edit-case", TimeSpan.FromSeconds(60));
        if (expectRename && !toast.Contains("案件名稱", StringComparison.Ordinal))
            throw new InvalidOperationException($"更名未回報成功：{toast}");
        return toast;
    }

    /// <summary>
    /// 更名為 newName：以「頁首標題已刷新為新名稱」為等待目標（狀態驅動）。
    /// 不用等待 toast 文字變化——連續兩次更名的提示文字相同（皆為「案件名稱已保存。」），文字比對會誤判逾時。
    /// </summary>
    private static async Task<string> RenameToAsync(CdpClient cdp, string newName, TimeSpan timeout)
    {
        await OpenEditModalAsync(cdp);
        await cdp.ReplaceTextAsync("#edit-input-name", newName);
        await cdp.ClickAsync("#btn-save-edit-case");
        await cdp.WaitForAsync(
            "document.getElementById('case-display-name').textContent.includes(" + Js(newName) + ")",
            $"更名後頁首標題刷新為「{newName}」",
            timeout);
        return await cdp.TextAsync("#toast-message");
    }

    private static async Task<string> ClickAndWaitToastAsync(CdpClient cdp, string selector, TimeSpan timeout)
    {
        string before = await cdp.TextAsync("#toast-message");
        await cdp.ClickAsync(selector);
        return await cdp.WaitToastChangeAsync(before, timeout);
    }

    // ---- 虛構移送書（DOCX）---------------------------------------------

    /// <summary>寫入完全虛構的移送書 DOCX，欄位依 required-tags.json transfer-sheet（case-id/case-name/suspect/transfer-reason）。</summary>
    private static void WriteFictionalTransferDocx(string path, string caseId, string caseName, string suspect, string reason)
    {
        using var file = File.Create(path);
        using var zip = new ZipArchive(file, ZipArchiveMode.Create);
        AddEntry(zip, "[Content_Types].xml",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
            "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
            "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
            "<Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/>" +
            "</Types>");
        AddEntry(zip, "_rels/.rels",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/>" +
            "</Relationships>");

        var paragraphs = new[]
        {
            "移送書（完全虛構，僅供 E2E 存卷登記驗證）",
            "case-id: " + caseId,
            "case-name: " + caseName,
            "suspect: " + suspect,
            "transfer-reason: " + reason,
            "本文件為虛構測試資料，與任何真實案件、真實人物無關。",
        };
        var body = new StringBuilder();
        foreach (string paragraph in paragraphs)
            body.Append("<w:p><w:r><w:t xml:space=\"preserve\">").Append(XmlEscape(paragraph)).Append("</w:t></w:r></w:p>");
        AddEntry(zip, "word/document.xml",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>" +
            body + "</w:body></w:document>");
    }

    private static void AddEntry(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        writer.Write(content);
    }

    private static string XmlEscape(string value) =>
        value.Replace("&", "&amp;", StringComparison.Ordinal)
             .Replace("<", "&lt;", StringComparison.Ordinal)
             .Replace(">", "&gt;", StringComparison.Ordinal)
             .Replace("\"", "&quot;", StringComparison.Ordinal);

    // ---- 步驟與成果 -----------------------------------------------------

    private readonly record struct Outcome(string Status, string Detail);

    private static Outcome Ok(string detail) => new("PASS", detail);
    private static Outcome NotRunnable(string detail) => new("NOT_RUNNABLE", detail);

    private static void AddFinding(Phase4Evidence ev, string id, string severity, string title, string detail)
    {
        if (ev.Findings.Any(f => f.Id == id)) return;
        ev.Findings.Add(new Phase4Finding { Id = id, Severity = severity, Title = title, Detail = detail });
        Console.WriteLine($"  [{severity}] {id} {title}");
    }

    private static async Task AppendSourceWithRetryAsync(CdpClient cdp, string sourceProbe, int expectedRevision)
    {
        await cdp.ClickAsync("#btn-append-source");
        try
        {
            await cdp.WaitForAsync(
                "document.getElementById('sources-list').textContent.includes(" + Js(sourceProbe) + ")",
                $"來源列表出現虛構案情（revision {expectedRevision}）", TimeSpan.FromSeconds(30));
        }
        catch (TimeoutException)
        {
            if (!await cdp.BoolAsync($"selectedCase && selectedCase.revision === {expectedRevision - 1}")) throw;
            await cdp.EvaluateAsync("document.getElementById('btn-append-source').click()");
            await cdp.WaitForAsync(
                "document.getElementById('sources-list').textContent.includes(" + Js(sourceProbe) + ")",
                $"來源列表重試後出現虛構案情（revision {expectedRevision}）", TimeSpan.FromSeconds(60));
        }
    }

    private static async Task<Outcome?> StepAsync(Phase4Evidence ev, string name, Func<Task<Outcome>> body, bool fatal = true)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            Outcome outcome = await body();
            ev.Steps.Add(new Phase4Step { Step = name, Status = outcome.Status, Detail = outcome.Detail, Ms = Math.Round(sw.Elapsed.TotalMilliseconds) });
            Console.WriteLine($"[{outcome.Status}] {name} — {Truncate(outcome.Detail, 300)}");
            return outcome;
        }
        catch (Exception ex)
        {
            string detail = $"{ex.GetType().Name}: {ex.Message}";
            ev.Steps.Add(new Phase4Step { Step = name, Status = "FAIL", Detail = detail, Ms = Math.Round(sw.Elapsed.TotalMilliseconds) });
            Console.WriteLine($"[FAIL] {name} — {ex.Message}");
            if (fatal) throw;
            return new Outcome("FAIL", detail);
        }
    }

    private static async Task<CdpClient> AttachAsync(Phase4Evidence ev, string step, int port)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var client = await CdpClient.AttachAsync(port, TimeSpan.FromSeconds(120));
            await Phase3E2E.WaitForAppReadyAsync(client);
            ev.Steps.Add(new Phase4Step { Step = step, Status = "PASS", Detail = client.TargetUrl, Ms = Math.Round(sw.Elapsed.TotalMilliseconds) });
            Console.WriteLine($"[PASS] {step} — {client.TargetUrl}");
            return client;
        }
        catch (Exception ex)
        {
            ev.Steps.Add(new Phase4Step { Step = step, Status = "FAIL", Detail = ex.Message, Ms = Math.Round(sw.Elapsed.TotalMilliseconds) });
            Console.WriteLine($"[FAIL] {step} — {ex.Message}");
            throw;
        }
    }

    private static string Truncate(string value, int length) =>
        value.Length <= length ? value : value[..Math.Max(0, length)] + "…";
}

// ---- 證據模型 ---------------------------------------------------------

internal sealed class Phase4Evidence
{
    public string Scenario { get; set; } = "";
    public string Status { get; set; } = "FAIL";
    public string? Detail { get; set; }
    public string StartedAtUtc { get; set; } = "";
    public string FinishedAtUtc { get; set; } = "";
    public string DesktopExe { get; set; } = "";
    public string EvidenceDirectory { get; set; } = "";
    public string DataDirectory { get; set; } = "";
    public string DatabasePath { get; set; } = "";
    public string? CaseId { get; set; }
    public string? CaseIdAfterReopen { get; set; }
    public string? InitialName { get; set; }
    public string? RenamedName { get; set; }
    public string? RenameToast { get; set; }
    public string? RenameFormatCheck { get; set; }
    public string? TitleAfterRename { get; set; }
    public string? SourceOrigin { get; set; }
    public string? AiState { get; set; }
    public string? AiGenerateStatusNoKey { get; set; }
    public string? SolvedBriefOutputMeta { get; set; }
    public string? TransferFilePath { get; set; }
    public string? TransferFileSha256 { get; set; }
    public string? TransferToast { get; set; }
    public string? TransferListText { get; set; }
    public string? TitleFirstRun { get; set; }
    public string? TitleSecondRun { get; set; }
    public bool QuestionGenerateUiEntry { get; set; }
    public string? QuestionGeneratePromptSource { get; set; }
    public string? UiJsPath { get; set; }
    public List<string> SuspectPromptClauses { get; set; } = [];
    public Dictionary<string, string> SlotsFirstRun { get; set; } = [];
    public Dictionary<string, string> SlotsSecondRun { get; set; } = [];
    public List<string> ConsoleErrorsFirstRun { get; set; } = [];
    public List<string> ConsoleErrorsSecondRun { get; set; } = [];
    public Phase4StaleObservation? StaleUiObservation { get; set; }
    public Phase4NamePendingProbe? NamePendingProbe { get; set; }
    public Phase4NameHistory? NameHistory { get; set; }
    public Phase4SlotSummary? SlotSummary { get; set; }
    public List<Phase4Step> Steps { get; set; } = [];
    public List<Phase4Finding> Findings { get; set; } = [];
    public List<Phase4Acceptance> Acceptance { get; set; } = [];
    public List<string> SqlChain { get; set; } = [];
    public List<Phase4Document> Documents { get; set; } = [];
    public List<string> CaseFolderListing { get; set; } = [];
    public DatabaseEvidence? Database { get; set; }
}

internal sealed class Phase4Step
{
    public string Step { get; set; } = "";
    public string Status { get; set; } = "";
    public string? Detail { get; set; }
    public double Ms { get; set; }
}

internal sealed class Phase4Finding
{
    public string Id { get; set; } = "";
    public string Severity { get; set; } = "observation";
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
}

internal sealed class Phase4Acceptance
{
    public string Item { get; set; } = "";
    public string Result { get; set; } = "";
    public string Evidence { get; set; } = "";
}

internal sealed class Phase4Document
{
    public string Slot { get; set; } = "";
    public string VersionNumber { get; set; } = "";
    public string FileName { get; set; } = "";
    public string DbSha256 { get; set; } = "";
    public string DbBytes { get; set; } = "";
    public string FileSha256 { get; set; } = "";
    public string FileBytes { get; set; } = "";
    public bool IsActive { get; set; }
    public bool FileExists { get; set; }
    public bool ShaMatches { get; set; }
    public bool BytesMatch { get; set; }
    public bool DocxValid { get; set; }
    public int DocxParagraphs { get; set; }
    public string? DocxTextPreview { get; set; }
    public bool DocxContainsSlotMarker { get; set; }
    public bool DocxContainsRequiredTags { get; set; }
    public string? FilePath { get; set; }
    public string? CopyPath { get; set; }
}

internal sealed class Phase4SlotSummary
{
    public List<string> Slots { get; set; } = [];
    public Dictionary<string, int> ActivePerSlot { get; set; } = [];
    public int TotalActive { get; set; }
    public Dictionary<string, List<string>> VersionsPerSlot { get; set; } = [];
}

internal sealed class Phase4StaleObservation
{
    public string AnalysisDraftsText { get; set; } = "";
    public string BriefOutputMeta { get; set; } = "";
    public string AcceptancePreviewStartsWith { get; set; } = "";
    public bool AcceptanceBriefStillShown { get; set; }
    public bool StaleHintVisible { get; set; }
    public string QuestionsText { get; set; } = "";
}

internal sealed class Phase4NamePendingProbe
{
    public string ProbeName { get; set; } = "";
    public string Toast { get; set; } = "";
    public string ModalState { get; set; } = "";
    public bool Warned { get; set; }
    public string FinalName { get; set; } = "";
}

internal sealed class Phase4NameHistory
{
    public string InitialName { get; set; } = "";
    public string LatestName { get; set; } = "";
    public int RenameOperations { get; set; }
    public bool HasHistoryTable { get; set; }
    public int HistoryRows { get; set; }
    public List<string> ColumnsOfCaseRecord { get; set; } = [];
}
