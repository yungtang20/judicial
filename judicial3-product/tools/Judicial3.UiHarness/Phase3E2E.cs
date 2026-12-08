using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;

namespace Judicial3.UiHarness;

/// <summary>
/// 票 06（Phase 3 退出條件 E2E）：以實際 UI（WebView2 + CDP，Playwright 模式）走完全鏈路，
/// 建案 → 案情來源 →（AI 草稿）→ 人工確認 → 被害人問句 → 實際回答 → 受理條陳（編輯→保存→確認）
/// → 匯出 Word → 關閉重開；再以唯讀 SQLite 查詢佐證「來源 revision → 人工確認 → 問答 → 條陳 → Word 版本 SHA-256」
/// 的追溯鏈，並重新讀取 DOCX（OpenXML 結構 + SHA-256）。
/// 全程只用虛構資料；必要步驟失敗即以 exit code 1 結束（fail-closed）。
/// AI 呼叫需真實 Key：環境無可用 Key 時 AI 步驟標 NOT_RUNNABLE，其餘鏈路照常驗證（R-20），不杜撰 AI 結果。
/// </summary>
internal static class Phase3E2E
{
    private const string FictionalCaseName = "【虛構】1151111E2E詐欺測試案";
    private const string FictionalSourceText =
        "【虛構 E2E 測試案情】2026年11月11日10時許，虛構被害人「林小美」在虛構地點臺北市○○區○○路○段○號前，" +
        "遭虛構涉嫌人「陳小華」佯稱網購訂單重複扣款、要求依指示操作自動櫃員機辦理退款，因而交付新臺幣一萬元。" +
        "林小美事後發覺受騙，至虛構派出所報案。本件為 E2E 驗證用完全虛構事實，與任何真實案件、真實人物無關。";
    private const string FictionalVictimName = "林小美";
    private const string FictionalVictimEditMarker = "（E2E 虛構補充：被害人陳述係以手機訊息聯繫，虛構測試內容）";
    private const string FictionalQuestion = "妳是如何發現受騙的？對方當時用什麼理由要求妳操作？";
    private const string FictionalQuestionPurpose = "釐清詐術內容與交付財物過程（虛構測試）";
    private const string FictionalAnswer = "對方自稱是網購客服，說我的訂單被重複扣款，要我照指示操作自動櫃員機辦理退款，後來才發現錢被轉走了。";
    private const string BriefEditMarker = "（E2E 虛構修改：承辦人覆核後定稿）";

    private static readonly JsonSerializerOptions EvidenceJson = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static int Run(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string exe = ResolveDesktopExe(args);
        string evidenceDir = Option(args, "--evidence")
            ?? Path.Combine(Directory.GetCurrentDirectory(), ".audit", "phase3-exit-e2e-20261111");
        evidenceDir = Path.GetFullPath(evidenceDir);
        Directory.CreateDirectory(evidenceDir);

        string? apiKey = Environment.GetEnvironmentVariable("JUDICIAL3_E2E_AI_KEY")
            ?? Environment.GetEnvironmentVariable("J3_API_KEY")
            ?? Environment.GetEnvironmentVariable("NVAPI_KEY")
            ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        string provider = Environment.GetEnvironmentVariable("JUDICIAL3_E2E_AI_PROVIDER")
            ?? (apiKey != null && apiKey.StartsWith("nvapi-", StringComparison.OrdinalIgnoreCase) ? "NVIDIA" : "Gemini");
        string model = Environment.GetEnvironmentVariable("JUDICIAL3_E2E_AI_MODEL")
            ?? (provider == "NVIDIA" ? "nvidia/nemotron-3.5-super-vl-120b-a12b" : "gemini-2.5-flash");

        apiKey = GuardExternalAiKey(apiKey, provider, model);

        Console.WriteLine($"桌面程式：{exe}");
        Console.WriteLine($"證據目錄：{evidenceDir}");
        Console.WriteLine($"AI Key：{(apiKey is null || apiKey.Length == 0 ? "無（AI 步驟預期 NOT_RUNNABLE）" : $"有（{provider}／{model}）")}");

        var input = ResolveCaseInput();
        Console.WriteLine($"案情來源：{input.Origin}");

        var all = new List<E2eEvidence>();
        int exit = 0;

        // 情境 1：AI 不可用（環境無可用 Key）——R-20：建案、人工詢問、條陳編輯、匯出 Word 必須照常可用。
        all.Add(RunGuarded(() => RunScenarioAsync(
            ScenarioKind.AiUnavailable, exe, evidenceDir, input, apiKey: null, provider, model, port: 0).GetAwaiter().GetResult()));

        // 情境 2：AI 可用（僅在環境提供真實 Key 時執行；否則 NOT_RUNNABLE）。
        if (apiKey is null || apiKey.Length == 0)
        {
            all.Add(new E2eEvidence
            {
                Scenario = "ai-available",
                Status = "NOT_RUNNABLE",
                Detail = "環境未提供 AI Key（JUDICIAL3_E2E_AI_KEY／J3_API_KEY／NVAPI_KEY／GEMINI_API_KEY 皆未設定）；不得杜撰 AI 生成結果。",
                StartedAtUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            });
        }
        else
        {
            all.Add(RunGuarded(() => RunScenarioAsync(
                ScenarioKind.AiAvailable, exe, evidenceDir, input, apiKey, provider, model, port: 0).GetAwaiter().GetResult()));
        }

        foreach (var ev in all)
        {
            if (ev.Scenario == "ai-available" && ev.Status == "NOT_RUNNABLE")
            {
                WriteNotRunnable(evidenceDir, ev);
                continue;
            }
            if (ev.Status != "PASS") exit = 1;
        }

        // 證據索引
        File.WriteAllText(
            Path.Combine(evidenceDir, "evidence-index.json"),
            JsonSerializer.Serialize(all, EvidenceJson),
            new UTF8Encoding(false));

        Console.WriteLine();
        Console.WriteLine("=== 結果 ===");
        foreach (var ev in all)
        {
            Console.WriteLine($"{ev.Scenario}：{ev.Status}{(ev.Detail is null ? "" : " — " + ev.Detail)}");
        }
        Console.WriteLine(exit == 0 ? "RESULT: PASS" : "RESULT: FAIL");
        return exit;
    }

    private static E2eEvidence RunGuarded(Func<E2eEvidence> body)
    {
        try
        {
            return body();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[FAIL] 情境執行例外：{ex}");
            return new E2eEvidence
            {
                Scenario = "unknown",
                Status = "FAIL",
                Detail = $"{ex.GetType().Name}: {ex.Message}",
                StartedAtUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            };
        }
    }

    private static void WriteNotRunnable(string evidenceDir, E2eEvidence ev)
    {
        string path = Path.Combine(evidenceDir, $"evidence-{ev.Scenario}.json");
        File.WriteAllText(path, JsonSerializer.Serialize(ev, EvidenceJson), new UTF8Encoding(false));
        Console.WriteLine($"NOT_RUNNABLE：{ev.Scenario}（{ev.Detail}）→ {path}");
    }

    private enum ScenarioKind
    {
        AiUnavailable,
        AiAvailable,
    }

    /// <summary>E2E 使用的案件輸入（票 06：AI 步驟需用核定黃金案例的虛構案情）。</summary>
    private sealed record CaseInput(string Origin, string CaseName, string SourceText, string VictimName, string SourceProbe);

    /// <summary>
    /// 來源文字優先取核定黃金案例 GC-01 的 factText（evaluation/round0/GOLD_CASES_v1.0.json，虛構且已核定）；
    /// 找不到檔案時退回本檔內建的虛構文字。兩者皆為完全虛構資料。
    /// </summary>
    private static CaseInput ResolveCaseInput()
    {
        var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
        while (directory != null)
        {
            string candidate = Path.Combine(directory.FullName, "evaluation", "round0", "GOLD_CASES_v1.0.json");
            if (File.Exists(candidate))
            {
                try
                {
                    using var document = JsonDocument.Parse(File.ReadAllText(candidate));
                    if (document.RootElement.TryGetProperty("cases", out var cases))
                    {
                        foreach (var item in cases.EnumerateArray())
                        {
                            if (!item.TryGetProperty("caseId", out var id) || id.GetString() != "GC-01") continue;
                            string text = item.TryGetProperty("factText", out var fact) ? fact.GetString() ?? "" : "";
                            if (text.Length == 0) continue;
                            return new CaseInput(
                                "GOLD_CASES_v1.0.json:GC-01（核定虛構案例）",
                                FictionalCaseName,
                                text,
                                "甲",
                                Probe(text));
                        }
                    }
                }
                catch
                {
                    // 檔案壞掉時改用內建虛構文字，不讓 harness 失敗。
                }
            }
            directory = directory.Parent;
        }
        return new CaseInput("內建虛構文字（未找到 GOLD_CASES_v1.0.json）", FictionalCaseName, FictionalSourceText, FictionalVictimName, Probe(FictionalSourceText));
    }

    private static string Probe(string text) => text.Length > 14 ? text[..14] : text;

    // ---- 情境主流程 ------------------------------------------------------

    private static async Task<E2eEvidence> RunScenarioAsync(
        ScenarioKind kind,
        string desktopExe,
        string evidenceDir,
        CaseInput input,
        string? apiKey,
        string provider,
        string model,
        int port)
    {
        string scenario = kind == ScenarioKind.AiAvailable ? "ai-available" : "ai-unavailable";
        var ev = new E2eEvidence
        {
            Scenario = scenario,
            DesktopExe = desktopExe,
            StartedAtUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            AiState = kind == ScenarioKind.AiAvailable ? $"key-available:{provider}/{model}" : "no-key",
            SourceOrigin = input.Origin,
        };
        Console.WriteLine();
        Console.WriteLine($"===== 情境：{scenario} =====");

        string dataDirectory = Path.Combine(Path.GetTempPath(), "judicial3-e2e-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataDirectory);
        ev.DataDirectory = dataDirectory;

        Program.EnsureNoDesktopProcess();
        string? caseId = null;
        bool failed = false;
        try
        {
            port = port > 0 ? port : FreePort();

            // ---- 第一次啟動：走完整條鏈 ----
            var proc = StartDesktop(desktopExe, dataDirectory, port);
            CdpClient? cdp = null;
            try
            {
                cdp = await AttachAsync(ev, "attach-first-run", port);
                await WaitForAppReadyAsync(cdp);

                string createdCaseId = "";
                await StepAsync(ev, "create-case", async () =>
                {
                    await cdp.ClickAsync("#btn-workspace-create");
                    await cdp.WaitForAsync("!document.getElementById('modal-create-case').hidden", "建立案件彈窗出現", TimeSpan.FromSeconds(20));
                    await cdp.ReplaceTextAsync("#modal-input-case-name", input.CaseName);
                    await cdp.ClickAsync("#btn-submit-create-case");
                    createdCaseId = await cdp.WaitCaseIdAsync(TimeSpan.FromSeconds(40));
                    return $"caseId={createdCaseId}；名稱={await cdp.TextAsync("#case-display-name")}";
                });
                caseId = createdCaseId;
                ev.CaseId = createdCaseId;

                await StepAsync(ev, "append-source", async () =>
                {
                    await cdp.ClickTabAsync("case-data");
                    await cdp.ReplaceTextAsync("#source-text", input.SourceText);
                    await cdp.EvaluateAsync("document.getElementById('btn-append-source').click()");
                    try
                    {
                        await cdp.WaitForAsync(
                            "document.getElementById('sources-list').textContent.includes(" + JsonSerializer.Serialize(input.SourceProbe) + ")",
                            "來源列表出現虛構案情",
                            TimeSpan.FromSeconds(30));
                    }
                    catch (TimeoutException)
                    {
                        string diagnostic = await cdp.EvalTextAsync(
                            "JSON.stringify({ textLength: document.getElementById('source-text')?.value.length, " +
                            "toast: document.getElementById('toast-message')?.textContent, " +
                            "sources: document.getElementById('sources-list')?.textContent, " +
                            "buttonDisabled: document.getElementById('btn-append-source')?.disabled, " +
                            "activeTab: document.querySelector('.tab-btn.active')?.dataset.tab, " +
                            "selectedCase, currentSourcesCount: currentSources.length, pendingCount: pending.size })");
                        throw new TimeoutException($"來源列表未更新；diag={diagnostic}");
                    }
                    return await cdp.TextAsync("#sources-list");
                });

                if (kind == ScenarioKind.AiAvailable)
                {
                    await StepAsync(ev, "ai-settings-save-key", async () =>
                    {
                        await cdp.ClickTabAsync("system-settings");
                        await cdp.WaitForAsync("!document.getElementById('tab-panel-system-settings').hidden", "系統設定頁籤開啟", TimeSpan.FromSeconds(15));
                        await cdp.ClickAsync("#btn-ai-clear-key");
                        await cdp.WaitForAsync("document.getElementById('ai-settings-status').textContent.includes('已清除')", "清除舊 Key", TimeSpan.FromSeconds(15));
                        await cdp.SelectAsync("#ai-provider-select", provider);
                        await cdp.ReplaceTextAsync("#ai-model-input", model);
                        await cdp.ReplaceTextAsync("#ai-key-input", apiKey!);
                        await cdp.ClickAsync("#btn-ai-save");
                        await cdp.WaitForAsync("document.getElementById('ai-settings-status').textContent.includes('DPAPI')", "AI Key 以 DPAPI 儲存", TimeSpan.FromSeconds(20));
                        await cdp.ClickAsync("#btn-ai-test");
                        await cdp.WaitForAsync(
                            "document.getElementById('ai-settings-status').textContent.includes('連線成功') || document.getElementById('ai-settings-status').textContent.includes('連線失敗')",
                            "AI 連線測試完成",
                            TimeSpan.FromSeconds(150));
                        string status = await cdp.TextAsync("#ai-settings-status");
                        if (!status.Contains("連線成功", StringComparison.Ordinal))
                        {
                            throw new InvalidOperationException($"AI 連線測試未成功：{status}");
                        }
                        return status;
                    });
                }

                if (kind == ScenarioKind.AiUnavailable)
                {
                    await StepAsync(ev, "ai-settings-memory-only-key", async () =>
                    {
                        await cdp.ClickTabAsync("system-settings");
                        await cdp.WaitForAsync("!document.getElementById('tab-panel-system-settings').hidden", "系統設定頁籤開啟", TimeSpan.FromSeconds(20));
                        await cdp.ReplaceTextAsync("#ai-model-input", "gemini-2.5-flash");
                        await cdp.ReplaceTextAsync("#ai-key-input", "e2e-memory-only-dummy-key");
                        await cdp.ClickAsync("#btn-ai-save");
                        await cdp.WaitForAsync(
                            "document.getElementById('ai-settings-status').textContent.includes('Key 僅暫存於本次執行記憶體')",
                            "AI Key 以記憶體暫存並回報",
                            TimeSpan.FromSeconds(30));
                        string saved = await cdp.TextAsync("#ai-settings-status");
                        await cdp.ClickAsync("#btn-ai-clear-key");
                        await cdp.WaitForAsync(
                            "document.getElementById('ai-settings-status').textContent.includes('API Key 已清除')",
                            "AI Key 已清除",
                            TimeSpan.FromSeconds(20));
                        await cdp.ClickTabAsync("case-data");
                        return saved;
                    });

                    await StepAsync(ev, "ai-settings-switch-default", async () =>
                    {
                        CommandResult(await CallDesktopCommandAsync(cdp, "ai.save_settings", new
                        {
                            name = "default", provider = "Gemini", model = "gemini-2.5-flash",
                            baseUrl = "", apiKey = "e2e-config-dummy-key", isDefault = true,
                        }));
                        CommandResult(await CallDesktopCommandAsync(cdp, "ai.save_settings", new
                        {
                            name = "secondary", provider = "NVIDIA", model = "nvidia/test-switch",
                            baseUrl = "", apiKey = "", isDefault = false,
                        }));
                        CommandResult(await CallDesktopCommandAsync(cdp, "ai.set_default", new { name = "secondary" }));
                        JsonElement settings = CommandResult(await CallDesktopCommandAsync(cdp, "ai.get_settings", new { }));
                        AssertJsonString(settings, "activeProvider", "NVIDIA");
                        AssertJsonString(settings, "activeModel", "nvidia/test-switch");
                        AssertJsonString(settings, "activeKeyName", "secondary");
                        return "既有設定切換後，Provider、Model 與作用中名稱一致";
                    });

                    await StepAsync(ev, "ai-settings-reject-partial-write", async () =>
                    {
                        JsonElement rejected = await CallDesktopCommandAsync(cdp, "ai.save_settings", new
                        {
                            name = "oversized", provider = "Gemini", model = "should-not-persist",
                            baseUrl = "", apiKey = new string('x', 501), isDefault = false,
                        });
                        if (rejected.GetProperty("ok").GetBoolean())
                            throw new InvalidOperationException("超長 API Key 必須被拒絕。");
                        JsonElement settings = CommandResult(await CallDesktopCommandAsync(cdp, "ai.get_settings", new { }));
                        if (settings.GetProperty("configs").EnumerateArray().Any(config =>
                            config.TryGetProperty("name", out var name) && name.GetString() == "oversized"))
                            throw new InvalidOperationException("失敗的設定仍寫入 system_setting。");
                        return "超長 API Key 被拒絕，且設定清單無部分寫入";
                    });

                    await StepAsync(ev, "ai-settings-delete-nonactive", async () =>
                    {
                        CommandResult(await CallDesktopCommandAsync(cdp, "ai.set_default", new { name = "default" }));
                        CommandResult(await CallDesktopCommandAsync(cdp, "ai.delete_config", new { name = "secondary" }));
                        JsonElement settings = CommandResult(await CallDesktopCommandAsync(cdp, "ai.get_settings", new { }));
                        AssertJsonString(settings, "activeProvider", "Gemini");
                        AssertJsonString(settings, "activeModel", "gemini-2.5-flash");
                        if (!settings.GetProperty("hasKey").GetBoolean())
                            throw new InvalidOperationException("刪除非啟用設定不得清除共用 API Key。");
                        if (settings.GetProperty("configs").EnumerateArray().Any(config =>
                            config.TryGetProperty("name", out var name) && name.GetString() == "secondary"))
                            throw new InvalidOperationException("刪除後仍殘留設定或無法解析項目。");
                        CommandResult(await CallDesktopCommandAsync(cdp, "ai.clear_key", new { }));
                        return "非啟用設定刪除後不可見，預設設定與金鑰狀態正確";
                    });

                    await StepAsync(ev, "procedure-review-ui", async () =>
                    {
                        await cdp.ClickTabAsync("legal-analysis");
                        await cdp.SelectAsync("#procedure-intake", "REPORT");
                        await cdp.SelectAsync("#procedure-intake_form", "ORAL");
                        await cdp.SelectAsync("#procedure-role", "VICTIM");
                        await cdp.SelectAsync("#procedure-role_change_pending", "NO");
                        await cdp.SelectAsync("#procedure-rights_expression", "NO");
                        await cdp.SelectAsync("#procedure-voluntary_material_received", "YES");
                        await cdp.ClickAsync("#btn-procedure-review");
                        await cdp.WaitForAsync(
                            "document.getElementById('procedure-review-output').textContent.includes('CLASSIFY_INTAKE') && " +
                            "document.getElementById('procedure-review-output').textContent.includes('REVIEW_VOLUNTARY_MATERIAL_INVENTORY')",
                            "程序篩檢顯示分類與自願資料檢查點",
                            TimeSpan.FromSeconds(20));
                        return await cdp.TextAsync("#procedure-review-status");
                    });

                    await StepAsync(ev, "police-powers-review-ui", async () =>
                    {
                        await cdp.ClickTabAsync("legal-analysis");
                        await cdp.SelectAsync("#police-location_is_public_or_lawfully_entered", "true");
                        await cdp.SelectAsync("#police-brought_to_duty_post", "false");
                        await cdp.SelectAsync("#police-objection_raised", "false");
                        await cdp.ClickAsync("input[name='article_6_grounds'][value='reasonable_suspicion_of_crime']");
                        await cdp.ClickAsync("input[name='article_7_measures'][value='ask_identity_data']");
                        await cdp.ClickAsync("#btn-police-powers-review");
                        await cdp.WaitForAsync(
                            "document.getElementById('police-powers-output').textContent.includes('SUPPORTED_BY_INPUT') && " +
                            "document.getElementById('police-powers-output').textContent.includes('D0080145:6')",
                            "警權篩檢顯示輸入支持與法源識別",
                            TimeSpan.FromSeconds(20));
                        return await cdp.TextAsync("#police-powers-status");
                    });
                }

                await StepAsync(ev, "ai-generate-analysis", async () =>
                {
                    await cdp.ClickTabAsync("legal-analysis");
                    await cdp.WaitForAsync("!document.getElementById('tab-panel-legal-analysis').hidden", "AI 分析頁籤開啟", TimeSpan.FromSeconds(15));
                    await cdp.ClickAsync("#btn-ai-generate");

                    // 現行 UI 先顯示出站預覽，使用者確認後才會送出；預覽失敗則以 toast 回報。
                    await cdp.WaitForAsync(
                        "!document.getElementById('modal-egress-preview').hidden || document.getElementById('toast-message').textContent.startsWith('預覽失敗')",
                        "AI 出站預覽或可理解的預覽失敗",
                        TimeSpan.FromSeconds(60));
                    bool previewOpen = await cdp.BoolAsync("!document.getElementById('modal-egress-preview').hidden");
                    if (!previewOpen)
                    {
                        string previewError = await cdp.TextAsync("#toast-message");
                        bool unexpectedDrafts = await cdp.BoolAsync("document.getElementById('analysis-drafts-container').childElementCount > 0");
                        if (unexpectedDrafts)
                        {
                            throw new InvalidOperationException("AI 預覽失敗但仍產生分析草稿，違反 fail-closed。");
                        }
                        ev.AiState = "no-key-preview-failed";
                        ev.Findings.Add($"AI 預覽未開啟，UI 以 toast 回報：{previewError}；未外傳、未產生草稿。");
                        return $"NOT_RUNNABLE：{previewError}（未外傳、未產生草稿）";
                    }

                    string payload = await cdp.TextAsync("#egress-payload-text");
                    string policy = await cdp.TextAsync("#egress-policy-line");
                    if (string.IsNullOrWhiteSpace(payload))
                    {
                        throw new InvalidOperationException("出站預覽未顯示實際外傳內容。");
                    }

                    if (kind == ScenarioKind.AiAvailable)
                    {
                        if (!policy.Contains("AllowApproved", StringComparison.Ordinal))
                        {
                            throw new InvalidOperationException($"出站政策非 AllowApproved：{policy}");
                        }
                        await cdp.EvaluateAsync(
                            "(() => { const c = document.getElementById('egress-confirm-check'); c.checked = true; c.dispatchEvent(new Event('change')); })()");
                        await cdp.WaitForAsync("!document.getElementById('btn-egress-confirm').disabled", "確認送出按鈕可用", TimeSpan.FromSeconds(15));
                        await cdp.ClickAsync("#btn-egress-confirm");
                        await cdp.WaitForAsync(
                            "document.getElementById('analysis-drafts-container').textContent.includes('草稿') || document.getElementById('toast-message').textContent.includes('送出失敗')",
                            "AI 草稿或送出失敗提示",
                            TimeSpan.FromSeconds(180));
                        string sendToast = await cdp.TextAsync("#toast-message");
                        if (sendToast.Contains("送出失敗", StringComparison.Ordinal))
                        {
                            throw new InvalidOperationException($"AI 送出失敗（已提供 Key）：{sendToast}");
                        }
                        return $"draft={await cdp.TextAsync("#analysis-drafts-container")}";
                    }

                    // AI 不可用情境：只驗證預覽與取消，不確認送出；不得產生任何草稿。
                    await cdp.ClickAsync("#btn-egress-cancel");
                    await cdp.WaitForAsync("document.getElementById('modal-egress-preview').hidden", "取消後關閉出站預覽", TimeSpan.FromSeconds(15));
                    bool hasDrafts = await cdp.BoolAsync("document.getElementById('analysis-drafts-container').childElementCount > 0");
                    if (hasDrafts)
                    {
                        throw new InvalidOperationException("取消外傳後仍產生分析草稿，違反 fail-closed。");
                    }
                    ev.AiState = "no-key-egress-cancelled";
                    return $"未提供 Key：已顯示外傳預覽（policy={policy.Trim()}）並取消；未外傳、未產生草稿";
                });

                if (kind == ScenarioKind.AiAvailable)
                {
                    await StepAsync(ev, "confirm-analysis", async () =>
                    {
                        await cdp.ClickAsync("button.btn-secondary:not([hidden])");
                        await cdp.WaitForAsync(
                            "document.getElementById('analysis-drafts-container').textContent.includes('已採用')",
                            "分析草稿經人工確認為已採用",
                            TimeSpan.FromSeconds(40));
                        return await cdp.TextAsync("#analysis-drafts-container");
                    });
                }

                await StepAsync(ev, "add-participant-victim", async () =>
                {
                    await cdp.ClickTabAsync("interview");
                    await cdp.WaitForAsync("!document.getElementById('tab-panel-interview').hidden", "詢問頁籤開啟", TimeSpan.FromSeconds(15));
                    await cdp.SelectAsync("#participant-role-select", "Victim");
                    await cdp.ReplaceTextAsync("#participant-name-input", input.VictimName);
                    await cdp.ClickAsync("#btn-add-participant");
                    await cdp.WaitForAsync(
                        "document.getElementById('participant-list').textContent.includes(" + JsonSerializer.Serialize(input.VictimName) + ")",
                        "人物清單出現虛構被害人",
                        TimeSpan.FromSeconds(30));
                    return await cdp.TextAsync("#participant-list");
                });

                await StepAsync(ev, "ai-generate-questions-cancel", async () =>
                {
                    await cdp.ClickTabAsync("interview");
                    await cdp.ClickAsync("#btn-ai-generate-questions");
                    await cdp.WaitForAsync("!document.getElementById('modal-egress-preview').hidden", "AI 問句外傳預覽開啟", TimeSpan.FromSeconds(60));
                    string kind = await cdp.EvalTextAsync("pendingEgress?.kind");
                    string dataClass = await cdp.EvalTextAsync("pendingEgress?.dataClass");
                    if (kind != "questions" || dataClass != "questions")
                        throw new InvalidOperationException($"問句預覽類別錯誤：kind={kind}, dataClass={dataClass}");
                    await cdp.ClickAsync("#btn-egress-cancel");
                    await cdp.WaitForAsync("document.getElementById('modal-egress-preview').hidden && !pendingEgress", "問句預覽已取消", TimeSpan.FromSeconds(20));
                    return "問句預覽類別正確；取消後無外傳、無 AI 問句";
                });

                await StepAsync(ev, "add-opening-question", async () =>
                {
                    await cdp.ReplaceTextAsync("#qa-text-input", FictionalQuestion);
                    await cdp.ReplaceTextAsync("#qa-purpose-input", FictionalQuestionPurpose);
                    await cdp.ClickAsync("#btn-start-opening-question");
                    await cdp.WaitForAsync(
                        "document.getElementById('qa-container').textContent.includes('如何發現受騙')",
                        "開放式第一題加入問答清單",
                        TimeSpan.FromSeconds(30));
                    return await cdp.TextAsync("#qa-container");
                });

                await StepAsync(ev, "confirm-question", async () =>
                {
                    await cdp.ClickAsync(".btn-qa-confirm");
                    await cdp.WaitForAsync(
                        "document.getElementById('qa-container').textContent.includes('已確認')",
                        "問句經人工確認為已確認",
                        TimeSpan.FromSeconds(30));
                    return "已確認";
                });

                await StepAsync(ev, "mark-question-asked", async () =>
                {
                    await cdp.ClickAsync(".btn-qa-asked");
                    await cdp.WaitForAsync(
                        "document.querySelector('.qa-answer-input') && !document.querySelector('.qa-answer-input').disabled",
                        "標記已提出後回答欄可用",
                        TimeSpan.FromSeconds(30));
                    return "已標記為實際提出";
                });

                await StepAsync(ev, "record-answer", async () =>
                {
                    await cdp.ReplaceTextAsync(".qa-answer-input", FictionalAnswer);
                    await cdp.ClickAsync(".btn-qa-answer");
                    await cdp.WaitForAsync(
                        "document.getElementById('qa-container').textContent.includes('錢被轉走了')",
                        "實際回答寫入並顯示",
                        TimeSpan.FromSeconds(30));
                    return FictionalAnswer;
                });

                await StepAsync(ev, "edit-and-save-brief", async () =>
                {
                    await cdp.ClickTabAsync("case-data");
                    await cdp.WaitForAsync("!document.getElementById('tab-panel-case-data').hidden", "案件資料頁籤開啟", TimeSpan.FromSeconds(15));
                    await cdp.WaitForAsync(
                        "document.getElementById('brief-preview').textContent.length > 0",
                        "條陳預覽已依模板組裝",
                        TimeSpan.FromSeconds(30));
                    string before = await cdp.TextAsync("#brief-preview");
                    await cdp.ReplaceTextAsync("#brief-preview", before.TrimEnd() + "\n" + BriefEditMarker);
                    string edited = await cdp.TextAsync("#brief-preview");
                    if (!edited.Contains(BriefEditMarker, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException("條陳預覽編輯後內容未反映在 DOM（contenteditable 寫入失敗）。");
                    }
                    await cdp.WaitForAsync("!document.getElementById('btn-save-brief').hidden", "「保存條陳」按鈕出現（編輯後顯示）", TimeSpan.FromSeconds(20));

                    string toastBefore = await cdp.TextAsync("#toast-message");
                    await cdp.ClickAsync("#btn-save-brief");
                    string toast = await cdp.WaitToastChangeAsync(toastBefore, TimeSpan.FromSeconds(40));
                    if (!toast.Contains("條陳已建立草稿版本（未確認）", StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException($"UI 未回報條陳草稿建立成功：{toast}");
                    }

                    await cdp.WaitForAsync("currentBriefs.some(b => b.state === 'Draft')", "條陳草稿已讀回", TimeSpan.FromSeconds(30));
                    await cdp.ClickTabAsync("brief");
                    await cdp.WaitForAsync("!document.getElementById('tab-panel-brief').hidden", "條陳輸出頁籤開啟", TimeSpan.FromSeconds(15));
                    string confirmBefore = await cdp.TextAsync("#toast-message");
                    await cdp.ClickAsync("#btn-confirm-brief");
                    string confirmToast = await cdp.WaitToastChangeAsync(confirmBefore, TimeSpan.FromSeconds(40));
                    if (!confirmToast.Contains("條陳已確認", StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException($"UI 未回報條陳確認成功：{confirmToast}");
                    }

                    await cdp.WaitForAsync(
                        "(() => { const m = document.getElementById('brief-output-meta').textContent; return m.includes('已確認') && !m.includes('尚未'); })()",
                        "條陳輸出面板更新為已確認",
                        TimeSpan.FromSeconds(30));
                    string meta = await cdp.TextAsync("#brief-output-meta");
                    string output = await cdp.TextAsync("#brief-output");
                    if (!meta.Contains("已確認", StringComparison.Ordinal) || meta.Contains("尚未", StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException($"條陳未顯示為已確認：{meta}");
                    }
                    if (meta.Contains("undefined", StringComparison.Ordinal))
                    {
                        ev.Findings.Add($"UI 顯示缺陷：條陳版本欄位為 undefined（meta='{meta}'）；app.js renderBriefOutput 讀 latest.revision，DTO 欄位為 sourceRevision。");
                    }
                    if (output.Length == 0)
                    {
                        ev.Findings.Add("產品缺陷：已確認條陳在 UI 為空（#brief-output 長度 0），DB 內有內容——BriefStore.ListBriefs 單一 section 讀回遺失（見 .scratch/surgical-refactor/defects/06-01）。");
                    }
                    return $"toast={toast}；confirm={confirmToast}；meta={meta}；brief-output.length={output.Length}";

                });

                await StepAsync(ev, "word-cta-removed", async () =>
                {
                    // T04③：條陳 Word 匯出 CTA 已移除（純文字交付）；斷言按鈕不存在，且純文字複製仍可用。
                    string exists = await cdp.EvalTextAsync("!!document.getElementById('btn-export-brief-docx')");
                    if (exists == "True" || exists == "true")
                        throw new InvalidOperationException("條陳 Word 匯出按鈕仍存在（CTA 未移除）。");
                    // 複製按鈕仍在（純文字交付入口）
                    string copyExists = await cdp.EvalTextAsync("!!document.getElementById('btn-copy-brief-output')");
                    if (copyExists == "False" || copyExists == "false")
                        throw new InvalidOperationException("條陳複製按鈕不存在（純文字交付入口遺失）。");
                    return "btn-export-brief-docx 不存在；btn-copy-brief-output 存在";
                });

                ev.ConsoleErrorsFirstRun = cdp.ConsoleErrors.ToList();
                ev.TitleFirstRun = await cdp.EvalTextAsync("document.title");
            }
            finally
            {
                cdp?.Dispose();
                Program.CloseCleanly(proc);
            }


            // ---- 第二次啟動：關閉重開後讀回同一案件（持久化） ----
            var proc2 = StartDesktop(desktopExe, dataDirectory, port);
            CdpClient? cdp2 = null;
            try
            {
                cdp2 = await AttachAsync(ev, "attach-second-run", port);
                await WaitForAppReadyAsync(cdp2);
                await StepAsync(ev, "reopen-case-persisted", async () =>
                {
                    string reopened = await cdp2.WaitCaseIdAsync(TimeSpan.FromSeconds(60));
                    if (!string.Equals(reopened, caseId, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException($"重開後自動開啟的案件 {reopened} 與原案件 {caseId} 不符。");
                    }
                    await cdp2.WaitForAsync(
                        "document.getElementById('sources-list').textContent.includes(" + JsonSerializer.Serialize(input.SourceProbe) + ")",
                        "重開後讀回來源",
                        TimeSpan.FromSeconds(40));
                    return $"caseId={reopened}";
                });
                await StepAsync(ev, "reopen-readback-chain", async () =>
                {
                    await cdp2.ClickTabAsync("interview");
                    await cdp2.WaitForAsync(
                        "document.getElementById('participant-list').textContent.includes(" + JsonSerializer.Serialize(input.VictimName) + ") && document.getElementById('qa-container').textContent.includes('錢被轉走了')",
                        "重開後讀回被害人、問句與回答",
                        TimeSpan.FromSeconds(40));
                    await cdp2.ClickTabAsync("case-data");
                    await cdp2.WaitForAsync(
                        "document.getElementById('brief-output-meta').textContent.includes('已確認')",
                        "重開後讀回已確認條陳",
                        TimeSpan.FromSeconds(40));
                    string meta = await cdp2.TextAsync("#brief-output-meta");
                    string brief = await cdp2.TextAsync("#brief-output");
                    if (!brief.Contains(BriefEditMarker, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException("重開後已確認條陳內容與匯出前不一致。");
                    }
                    return meta;
                });
                await StepAsync(ev, "opening-question-defaults", async () =>
                {
                    JsonElement separateCase = CommandResult(await CallDesktopCommandAsync(cdp2, "case.create", new
                    {
                        name = "【虛構】開放式問句預設測試",
                    }));
                    string separateCaseId = separateCase.GetProperty("caseId").GetString()!;
                    JsonElement participant = CommandResult(await CallDesktopCommandAsync(cdp2, "participant.add", new
                    {
                        caseId = separateCaseId, name = "乙", role = "Victim", aliases = Array.Empty<string>(),
                    }));
                    JsonElement question = CommandResult(await CallDesktopCommandAsync(cdp2, "question.add_opening", new
                    {
                        caseId = separateCaseId, targetId = participant.GetProperty("id").GetGuid().ToString("D"), sources = Array.Empty<object>(),
                    }));
                    AssertJsonString(question, "text", "請你就本案發生的經過，從頭到尾按時間順序完整說明一次；包含當時的時間、地點、你在做什麼、看到與聽到什麼，以及是否有人在場；如有，請說明。");
                    AssertJsonString(question, "purpose", "程序第一題：請受詢人完整陳述（開放式問法，不預設罪名或特定構成要件）");
                    return "省略文字與目的時，實際命令回傳既有中立範本";
                });
                ev.ConsoleErrorsSecondRun = cdp2.ConsoleErrors.ToList();
                ev.TitleSecondRun = await cdp2.EvalTextAsync("document.title");
            }
            finally
            {
                cdp2?.Dispose();
                Program.CloseCleanly(proc2);
            }


            // ---- 唯讀 SQLite 佐證 + DOCX 重讀 ----
            string dbPath = Path.Combine(dataDirectory, "development.sqlite3");
            string scenarioDir = Path.Combine(evidenceDir, "artifacts-" + scenario);
            Directory.CreateDirectory(scenarioDir);
            var verified = Step(ev, "sqlite-readonly-chain", () => VerifyDatabase(dbPath, caseId!, scenarioDir, input, ev.Findings));
            ev.SqlChain = verified.Lines;
            ev.Database = verified.Database;
            ev.Docx = verified.Docx;
            ev.Outcome = verified.Passed ? "PASS" : "FAIL";

            // 頁面不得出現 JS 例外（票 05 的 ReferenceError 類回歸守門）。
            await StepAsync(ev, "no-console-errors", async () =>
            {
                var messages = ev.ConsoleErrorsFirstRun.Concat(ev.ConsoleErrorsSecondRun).ToList();
                bool titleError = IsErrorTitle(ev.TitleFirstRun) || IsErrorTitle(ev.TitleSecondRun);
                if (titleError || messages.Count > 0)
                {
                    throw new InvalidOperationException(
                        $"UI 出現 JS 例外：title='{ev.TitleFirstRun}'／'{ev.TitleSecondRun}'；console={string.Join(" | ", messages)}");
                }
                return $"title='{ev.TitleFirstRun}'（第一次）／'{ev.TitleSecondRun}'（第二次）；console 錯誤 0";
            });
        }
        catch (Exception ex)
        {
            failed = true;
            ev.Detail = $"{ex.GetType().Name}: {ex.Message}";
            Console.WriteLine($"[FAIL] {scenario}：{ex.Message}");
        }

        ev.Status = failed || ev.Outcome != "PASS" ? "FAIL" : "PASS";
        if (ev.Status == "FAIL" && ev.Detail is null)
        {
            ev.Detail = "唯讀 SQLite／DOCX 追溯鏈查核失敗（見 steps 與 sqlChain）。";
        }
        ev.FinishedAtUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        if (ev.Findings.Count > 0)
        {
            Console.WriteLine("--- 觀察到的缺陷／異常 ---");
            foreach (string finding in ev.Findings) Console.WriteLine("  [FINDING] " + finding);
        }
        string outPath = Path.Combine(evidenceDir, $"evidence-{scenario}.json");
        File.WriteAllText(outPath, JsonSerializer.Serialize(ev, EvidenceJson), new UTF8Encoding(false));
        Console.WriteLine($"證據：{outPath}");
        return ev;
    }

    // ---- 唯讀 SQLite 佐證 + DOCX 驗證 ------------------------------------

    private sealed record ChainResult(bool Passed, List<string> Lines, DatabaseEvidence Database, DocxEvidence? Docx);

    private static ChainResult Step(E2eEvidence ev, string name, Func<ChainResult> body)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var result = body();
            ev.Steps.Add(new E2eStep
            {
                Step = name,
                Status = result.Passed ? "PASS" : "FAIL",
                Detail = $"{result.Lines.Count} 項查核，失敗 {result.Lines.Count(l => l.StartsWith("FAIL"))} 項",
                Ms = Math.Round(sw.Elapsed.TotalMilliseconds),
            });
            foreach (string line in result.Lines) Console.WriteLine("  " + line);
            return result;
        }
        catch (Exception ex)
        {
            ev.Steps.Add(new E2eStep { Step = name, Status = "FAIL", Detail = ex.Message, Ms = Math.Round(sw.Elapsed.TotalMilliseconds) });
            Console.WriteLine($"[FAIL] {name} — {ex.Message}");
            throw;
        }
    }

    private static ChainResult VerifyDatabase(string dbPath, string caseId, string artifactDir, CaseInput input, List<string> findings)
    {
        var lines = new List<string>();
        bool passed = true;

        void Check(string label, bool condition, string observed)
        {
            if (!condition) passed = false;
            lines.Add($"{(condition ? "OK" : "FAIL")}: {label} → {observed}");
        }

        // 以唯讀模式複本查核：先複製（含 WAL/SHM）以取得穩定快照，再做唯讀連線。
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
            write.CommandText = "INSERT INTO system_setting(key, value, updated_at) VALUES ('e2e-should-fail', 'x', 'x')";
            write.ExecuteNonQuery();
            Check("唯讀連線拒絕寫入", false, "寫入竟然成功（非唯讀！）");
        }
        catch (SqliteException ex)
        {
            Check("唯讀連線拒絕寫入", ex.SqliteErrorCode == 8 || ex.Message.Contains("readonly", StringComparison.OrdinalIgnoreCase), ex.Message);
        }

        string caseRevision = ScalarString(connection, "SELECT revision FROM case_record WHERE id = $case", caseId) ?? "";
        lines.Add($"查詢：case_record → id={caseId} revision={caseRevision} name={ScalarString(connection, "SELECT initial_name FROM case_record WHERE id = $case", caseId)}");

        var sources = Rows(connection,
            "SELECT revision, content FROM source_record WHERE case_id = $case ORDER BY revision", caseId);
        string latestSourceRevision = sources.Count == 0 ? "" : sources[^1][0];
        Check("來源已寫入且為虛構案情",
            sources.Count == 1 && sources[0][1].Contains(input.SourceProbe, StringComparison.Ordinal),
            $"{sources.Count} 筆；revision={string.Join(",", sources.Select(s => s[0]))}");
        Check("案件 revision 與來源 revision 一致（來源 → 案件）",
            caseRevision.Length > 0 && caseRevision == latestSourceRevision,
            $"case={caseRevision}, source={latestSourceRevision}");

        var analyses = Rows(connection, "SELECT state, source_revision FROM analysis_draft WHERE case_id = $case ORDER BY rowid", caseId);
        lines.Add($"查詢：analysis_draft → {analyses.Count} 筆{(analyses.Count == 0 ? "（AI 步驟 NOT_RUNNABLE，無草稿）" : "：" + string.Join("; ", analyses.Select(a => $"{a[0]}/rev{a[1]}")))}");

        var participants = Rows(connection, "SELECT name, role FROM participant WHERE case_id = $case ORDER BY rowid", caseId);
        Check("虛構被害人已寫入",
            participants.Any(p => p[0] == input.VictimName && p[1] == "Victim"),
            string.Join("; ", participants.Select(p => $"{p[0]}/{p[1]}")));

        var questions = Rows(connection, "SELECT id, review, content FROM question WHERE case_id = $case ORDER BY rowid", caseId);
        Check("問句已寫入且經人工確認",
            questions.Count == 1 && questions[0][1] == "Confirmed" && questions[0][2].Contains("如何發現受騙", StringComparison.Ordinal),
            string.Join("; ", questions.Select(q => $"{q[1]}:{q[2]}")));

        var questionSources = questions.Count == 0
            ? []
            : Rows(connection, "SELECT revision FROM question_source WHERE question_id = $id", questions[0][0]);
        Check("問句引用來源 revision（問答 → 來源）",
            questionSources.Count > 0 && questionSources[0][0] == latestSourceRevision,
            $"question_source.revision={string.Join(",", questionSources.Select(s => s[0]))}, source={latestSourceRevision}");

        var answers = questions.Count == 0
            ? []
            : Rows(connection, "SELECT content, question_id FROM answer_record WHERE question_id = $id", questions[0][0]);
        Check("實際回答已寫入並繫於該問句",
            answers.Count == 1 && answers[0][0].Contains("錢被轉走", StringComparison.Ordinal) && questions.Count == 1 && answers[0][1] == questions[0][0],
            $"{answers.Count} 筆：{string.Join("; ", answers.Select(a => a[0]))}");

        var briefs = Rows(connection, "SELECT id, state, slot, source_revision FROM brief WHERE case_id = $case ORDER BY rowid", caseId);
        Check("條陳已寫入且為已確認受理條陳",
            briefs.Count == 1 && briefs[0][1] == "Confirmed" && briefs[0][2] == "Acceptance",
            string.Join("; ", briefs.Select(b => $"{b[1]}/{b[2]}/rev{b[3]}")));
        Check("條陳來源版本等於案件當前 revision（條陳 → 來源）",
            briefs.Count == 1 && briefs[0][3] == caseRevision,
            $"brief.source_revision={(briefs.Count == 1 ? briefs[0][3] : "n/a")}, case={caseRevision}");

        var sections = briefs.Count == 0
            ? []
            : Rows(connection, "SELECT heading, content FROM brief_section WHERE brief_id = $id ORDER BY position", briefs[0][0]);
        Check("條陳內文含本次 UI 編輯內容（條陳 → 人工編輯）",
            sections.Count == 1 && sections[0][1].Contains(BriefEditMarker, StringComparison.Ordinal),
            $"sections={sections.Count}；heading={string.Join("|", sections.Select(s => s[0]))}");

        var docs = Rows(connection,
            "SELECT id, slot, version_number, file_name, sha256, bytes, is_active FROM document_version WHERE case_id = $case ORDER BY slot, version_number",
            caseId);
        var acceptance = docs.Where(d => d[1] == "Acceptance").ToList();
        // T04③＋ADR 0001：條陳純文字交付，受理情境不匯出 Word；
        // document_version 表保留（歷史版本若存在仍列示），無新匯出屬預期。
        Check("條陳 Word 匯出 CTA 移除後無新 Word 版本登記（純文字交付）",
            acceptance.Count == 0,
            docs.Count == 0
                ? "無任何 document_version（受理條陳純文字交付，不產 Word）"
                : string.Join("; ", docs.Select(d => $"{d[1]}#v{d[2]} active={d[6]}")));

        database.Tables = new Dictionary<string, long>
        {
            ["case_record"] = ScalarLong(connection, "SELECT COUNT(1) FROM case_record"),
            ["source_record"] = ScalarLong(connection, "SELECT COUNT(1) FROM source_record"),
            ["analysis_draft"] = ScalarLong(connection, "SELECT COUNT(1) FROM analysis_draft"),
            ["participant"] = ScalarLong(connection, "SELECT COUNT(1) FROM participant"),
            ["question"] = ScalarLong(connection, "SELECT COUNT(1) FROM question"),
            ["answer_record"] = ScalarLong(connection, "SELECT COUNT(1) FROM answer_record"),
            ["brief"] = ScalarLong(connection, "SELECT COUNT(1) FROM brief"),
            ["document_version"] = ScalarLong(connection, "SELECT COUNT(1) FROM document_version"),
        };

        return new ChainResult(passed, lines, database, null);
    }

    internal static DocxEvidence InspectDocx(string path, byte[] bytes, string sha)
    {
        var ev = new DocxEvidence { Path = path, Sha256 = sha, Bytes = bytes.LongLength };
        using var stream = new MemoryStream(bytes);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        ev.Entries = zip.Entries.Select(e => e.FullName).OrderBy(n => n, StringComparer.Ordinal).ToList();
        ev.HasContentTypes = zip.GetEntry("[Content_Types].xml") != null;
        ev.HasRelationships = zip.GetEntry("_rels/.rels") != null;
        var docEntry = zip.GetEntry("word/document.xml");
        ev.HasDocumentPart = docEntry != null;

        if (ev.HasContentTypes)
        {
            using var reader = new StreamReader(zip.GetEntry("[Content_Types].xml")!.Open(), Encoding.UTF8);
            string contentTypes = reader.ReadToEnd();
            ev.ContentTypesDeclaration = contentTypes;
            ev.ContentTypesValid = contentTypes.Contains("wordprocessingml.document.main+xml", StringComparison.Ordinal);
        }
        if (ev.HasRelationships)
        {
            using var reader = new StreamReader(zip.GetEntry("_rels/.rels")!.Open(), Encoding.UTF8);
            string rels = reader.ReadToEnd();
            ev.RelationshipsValid = rels.Contains("officeDocument", StringComparison.Ordinal) && rels.Contains("word/document.xml", StringComparison.Ordinal);
        }
        if (docEntry != null)
        {
            using var reader = new StreamReader(docEntry.Open(), Encoding.UTF8);
            string xml = reader.ReadToEnd();
            var doc = System.Xml.Linq.XDocument.Parse(xml);
            System.Xml.Linq.XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            ev.Paragraphs = doc.Descendants(w + "p").Count();
            ev.Text = string.Concat(doc.Descendants(w + "t").Select(t => t.Value));
            ev.XmlValid = true;
        }
        return ev;
    }

    // ---- SQLite 小工具 --------------------------------------------------

    internal static List<string[]> Rows(SqliteConnection connection, string sql, params string[] parameters)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        // 參數名稱由 SQL 本文推導（$case／$id…），呼叫端依出現順序傳值。
        var names = System.Text.RegularExpressions.Regex.Matches(sql, @"\$[A-Za-z_][A-Za-z0-9_]*")
            .Select(m => m.Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (names.Length != parameters.Length)
        {
            throw new InvalidOperationException($"SQL 參數數量不符：{sql}（需要 {names.Length}，提供 {parameters.Length}）");
        }
        for (int i = 0; i < parameters.Length; i++) command.Parameters.AddWithValue(names[i], parameters[i]);
        using var reader = command.ExecuteReader();
        var rows = new List<string[]>();
        while (reader.Read())
        {
            var row = new string[reader.FieldCount];
            for (int i = 0; i < reader.FieldCount; i++) row[i] = reader.IsDBNull(i) ? "" : reader.GetValue(i).ToString() ?? "";
            rows.Add(row);
        }
        return rows;
    }

    private static string? ScalarString(SqliteConnection connection, string sql, string? parameter)
    {
        var rows = parameter is null ? Rows(connection, sql) : Rows(connection, sql, parameter);
        return rows.Count == 0 || rows[0].Length == 0 ? null : rows[0][0];
    }

    internal static long ScalarLong(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar() ?? 0L, CultureInfo.InvariantCulture);
    }

    // ---- UI 輔助 --------------------------------------------------------

    internal static bool IsErrorTitle(string? title) =>
        title is not null &&
        (title.StartsWith("JSERR", StringComparison.Ordinal) || title.StartsWith("PROMISE_ERR", StringComparison.Ordinal));

    private static async Task<CdpClient> AttachAsync(E2eEvidence ev, string step, int port)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var client = await CdpClient.AttachAsync(port, TimeSpan.FromSeconds(120));
            ev.Steps.Add(new E2eStep
            {
                Step = step,
                Status = "PASS",
                Detail = client.TargetUrl,
                Ms = Math.Round(sw.Elapsed.TotalMilliseconds),
            });
            Console.WriteLine($"[PASS] {step} — {client.TargetUrl}");
            return client;
        }
        catch (Exception ex)
        {
            ev.Steps.Add(new E2eStep { Step = step, Status = "FAIL", Detail = ex.Message, Ms = Math.Round(sw.Elapsed.TotalMilliseconds) });
            Console.WriteLine($"[FAIL] {step} — {ex.Message}");
            throw;
        }
    }

    internal static async Task WaitForAppReadyAsync(CdpClient cdp)
    {
        await cdp.WaitForAsync(
            "(() => { const b = document.getElementById('btn-workspace-create'); if (!b) return false; " +
            "const r = b.getBoundingClientRect(); return !b.disabled && r.width >= 1 && r.height >= 1; })()",
            "WebView2 內容就緒（建立案件按鈕可見且可用）",
            TimeSpan.FromSeconds(120));
    }

    private static async Task<JsonElement> CallDesktopCommandAsync(CdpClient cdp, string command, object payload)
    {
        string payloadJson = JsonSerializer.Serialize(payload);
        string expression = $$"""
            (async () => {
              const payload = {{payloadJson}};
              const requestId = crypto.randomUUID();
              return await new Promise((resolve, reject) => {
                const timer = setTimeout(() => {
                  chrome.webview.removeEventListener('message', onMessage);
                  reject(new Error('desktop command timeout'));
                }, 15000);
                function onMessage(event) {
                  const data = event.data;
                  if (!data || data.requestId !== requestId) return;
                  clearTimeout(timer);
                  chrome.webview.removeEventListener('message', onMessage);
                  resolve({ ok: Boolean(data.ok), result: data.result ?? null, error: data.error ?? null });
                }
                chrome.webview.addEventListener('message', onMessage);
                chrome.webview.postMessage({ version: 1, requestId, command: {{JsonSerializer.Serialize(command)}}, ...payload });
              });
            })()
            """;
        return await cdp.EvaluateAsync(expression);
    }

    private static JsonElement CommandResult(JsonElement response)
    {
        if (!response.GetProperty("ok").GetBoolean())
            throw new InvalidOperationException(response.GetProperty("error").GetString() ?? "桌面命令失敗。");
        return response.GetProperty("result");
    }

    private static void AssertJsonString(JsonElement value, string propertyName, string expected)
    {
        string? actual = value.GetProperty(propertyName).GetString();
        if (actual != expected)
            throw new InvalidOperationException($"{propertyName} 應為 {expected}，實際為 {actual}。");
    }

    private static async Task<string?> StepAsync(E2eEvidence ev, string name, Func<Task<string?>> body)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            string? detail = await body();
            ev.Steps.Add(new E2eStep { Step = name, Status = "PASS", Detail = detail, Ms = Math.Round(sw.Elapsed.TotalMilliseconds) });
            Console.WriteLine($"[PASS] {name}{(string.IsNullOrEmpty(detail) ? "" : " — " + Truncate(detail, 400))}");
            return detail;
        }
        catch (Exception ex)
        {
            ev.Steps.Add(new E2eStep { Step = name, Status = "FAIL", Detail = ex.Message, Ms = Math.Round(sw.Elapsed.TotalMilliseconds) });
            Console.WriteLine($"[FAIL] {name} — {ex.Message}");
            throw;
        }
    }

    private static string Truncate(string value, int length) =>
        value.Length <= length ? value : value[..length] + "…";

    /// <summary>
    /// 只有明確設定 JUDICIAL3_E2E_AI_ALLOW_EXTERNAL=1 且模型不在中國大陸模型清單時，才允許使用環境金鑰。
    /// 未授權或命中禁用模型時一律視為無 Key（NOT_RUNNABLE），避免測試工具自動外傳。
    /// </summary>
    internal static string? GuardExternalAiKey(string? apiKey, string provider, string model)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) return null;
        bool allowed = string.Equals(Environment.GetEnvironmentVariable("JUDICIAL3_E2E_AI_ALLOW_EXTERNAL"), "1", StringComparison.Ordinal);
        string[] banned = ["z-ai", "glm", "qwen", "deepseek", "moonshot", "zhipu", "baidu", "alibaba", "tencent", "01.ai", "yi-"];
        bool bannedHit = banned.Any(token =>
            model.Contains(token, StringComparison.OrdinalIgnoreCase) ||
            provider.Contains(token, StringComparison.OrdinalIgnoreCase));
        if (!allowed || bannedHit)
        {
            Console.WriteLine("BLOCKED: 環境存在 AI Key，但未設定 JUDICIAL3_E2E_AI_ALLOW_EXTERNAL=1 或模型屬禁用清單；AI 步驟改標 NOT_RUNNABLE。");
            return null;
        }
        return apiKey;
    }

    internal static string ResolveDesktopExe(string[] args)
    {
        string? explicitPath = Option(args, "--exe");
        if (explicitPath != null)
        {
            if (!File.Exists(explicitPath)) throw new FileNotFoundException($"找不到指定的桌面程式：{explicitPath}");
            return Path.GetFullPath(explicitPath);
        }

        var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
        while (dir != null)
        {
            string candidate = Path.Combine(
                dir.FullName, "src", "Judicial3.Desktop", "bin", "Debug", "net10.0-windows", "Judicial3.Desktop.exe");
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new FileNotFoundException("找不到 Judicial3.Desktop.exe，請先建置，或以 --exe 指定路徑。");
    }

    internal static string? Option(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    internal static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    internal static Process StartDesktop(string exePath, string dataDirectory, int port)
    {
        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            UseShellExecute = false,
        };
        psi.Environment["JUDICIAL3_DEV_DATA_DIRECTORY"] = dataDirectory;
        psi.Environment["WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS"] =
            $"--force-renderer-accessibility --remote-debugging-port={port}";
        return Process.Start(psi) ?? throw new InvalidOperationException("無法啟動桌面程序。");
    }
}

// ---- 證據模型 ---------------------------------------------------------

internal sealed class E2eEvidence
{
    public string Scenario { get; set; } = "";
    public string Status { get; set; } = "FAIL";
    public string? Detail { get; set; }
    public string StartedAtUtc { get; set; } = "";
    public string FinishedAtUtc { get; set; } = "";
    public string DesktopExe { get; set; } = "";
    public string DataDirectory { get; set; } = "";
    public string? CaseId { get; set; }
    public string? SourceOrigin { get; set; }
    public string? AiState { get; set; }
    public string? Outcome { get; set; }
    public string? TitleFirstRun { get; set; }
    public string? TitleSecondRun { get; set; }
    public List<string> ConsoleErrorsFirstRun { get; set; } = [];
    public List<string> ConsoleErrorsSecondRun { get; set; } = [];
    public List<E2eStep> Steps { get; set; } = [];
    public List<string> Findings { get; set; } = [];
    public List<string> SqlChain { get; set; } = [];
    public DatabaseEvidence? Database { get; set; }
    public DocxEvidence? Docx { get; set; }
}

internal sealed class E2eStep
{
    public string Step { get; set; } = "";
    public string Status { get; set; } = "";
    public string? Detail { get; set; }
    public double Ms { get; set; }
}

internal sealed class DatabaseEvidence
{
    public string SourcePath { get; set; } = "";
    public string ReadOnlyCopyPath { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long Bytes { get; set; }
    public Dictionary<string, long> Tables { get; set; } = [];
}

internal sealed class DocxEvidence
{
    public string Path { get; set; } = "";
    public string? CopyPath { get; set; }
    public string Sha256 { get; set; } = "";
    public long Bytes { get; set; }
    public List<string> Entries { get; set; } = [];
    public bool HasContentTypes { get; set; }
    public bool HasRelationships { get; set; }
    public bool HasDocumentPart { get; set; }
    public bool ContentTypesValid { get; set; }
    public string? ContentTypesDeclaration { get; set; }
    public bool RelationshipsValid { get; set; }
    public bool XmlValid { get; set; }
    public int Paragraphs { get; set; }
    public string Text { get; set; } = "";
}

// ---- 極簡 CDP 客戶端（Playwright 模式：以瀏覽器層輸入驅動實際 UI）----------

internal sealed class CdpClient : IDisposable
{
    private readonly ClientWebSocket socket;
    private readonly List<string> consoleErrors = [];
    private int nextId;

    public string TargetUrl { get; private set; } = "";
    public IReadOnlyList<string> ConsoleErrors => consoleErrors;

    private CdpClient(ClientWebSocket socket) => this.socket = socket;

    public static async Task<CdpClient> AttachAsync(int port, TimeSpan timeout)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        string? wsUrl = null;
        string targetUrl = "";
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline && wsUrl == null)
        {
            try
            {
                string json = await http.GetStringAsync($"http://127.0.0.1:{port}/json/list");
                using var document = JsonDocument.Parse(json);
                foreach (var target in document.RootElement.EnumerateArray())
                {
                    if (!target.TryGetProperty("type", out var type) || type.GetString() != "page") continue;
                    if (!target.TryGetProperty("url", out var url)) continue;
                    string urlValue = url.GetString() ?? "";
                    if (!urlValue.Contains("index.html", StringComparison.Ordinal)) continue;
                    wsUrl = target.GetProperty("webSocketDebuggerUrl").GetString();
                    targetUrl = urlValue;
                    break;
                }
            }
            catch
            {
                // CDP 端點尚未就緒，繼續輪詢
            }
            if (wsUrl == null) await Task.Delay(250);
        }

        if (wsUrl == null) throw new TimeoutException($"無法連上 WebView2 CDP 端點（port {port}）。");

        var socket = new ClientWebSocket();
        await socket.ConnectAsync(new Uri(wsUrl), CancellationToken.None);
        var client = new CdpClient(socket) { TargetUrl = targetUrl };
        await client.SendAsync("Runtime.enable", null);
        await client.SendAsync("Page.enable", null);
        return client;
    }

    public async Task<JsonElement> SendAsync(string method, object? parameters)
    {
        int id = Interlocked.Increment(ref nextId);
        var message = new JsonObject { ["id"] = id, ["method"] = method };
        if (parameters is JsonNode node) message["params"] = node;
        else if (parameters != null) message["params"] = JsonSerializer.SerializeToNode(parameters);
        await SendRawAsync(message.ToJsonString());

        while (true)
        {
            string raw = await ReceiveRawAsync();
            using var document = JsonDocument.Parse(raw);
            var root = document.RootElement;
            if (root.TryGetProperty("id", out var responseId) && responseId.GetInt32() == id)
            {
                if (root.TryGetProperty("error", out var error))
                {
                    throw new InvalidOperationException($"CDP {method} 失敗：{error}");
                }
                return root.TryGetProperty("result", out var result) ? result.Clone() : default;
            }
            if (root.TryGetProperty("method", out var eventName))
            {
                string name = eventName.GetString() ?? "";
                if (name == "Runtime.exceptionThrown")
                {
                    consoleErrors.Add("exceptionThrown: " + Truncate(root.GetProperty("params").ToString(), 300));
                }
                else if (name == "Runtime.consoleAPICalled")
                {
                    var p = root.GetProperty("params");
                    string level = p.TryGetProperty("type", out var t) ? t.GetString() ?? "" : "";
                    if (level is "error" or "warning")
                    {
                        consoleErrors.Add($"{level}: " + Truncate(p.ToString(), 300));
                    }
                }
            }
        }
    }

    public async Task<JsonElement> EvaluateAsync(string expression)
    {
        var result = await SendAsync("Runtime.evaluate", new
        {
            expression,
            returnByValue = true,
            awaitPromise = true,
        });
        if (result.ValueKind == JsonValueKind.Object && result.TryGetProperty("exceptionDetails", out var exception))
        {
            throw new InvalidOperationException("頁面 JS 例外：" + Truncate(exception.ToString(), 400));
        }
        return result.ValueKind == JsonValueKind.Object && result.TryGetProperty("result", out var inner) &&
               inner.TryGetProperty("value", out var value)
            ? value.Clone()
            : default;
    }

    public async Task<string> TextAsync(string selector)
    {
        var value = await EvaluateAsync(
            $"(() => {{ const el = document.querySelector({JsonSerializer.Serialize(selector)}); return el ? (el.value !== undefined && el.tagName !== 'DIV' ? el.value : el.textContent) : ''; }})()");
        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
    }

    /// <summary>對任意運算式求值並取回字串（例：document.title）。</summary>
    public async Task<string> EvalTextAsync(string expression)
    {
        var value = await EvaluateAsync(expression);
        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
    }

    public async Task<bool> BoolAsync(string expression)
    {
        var value = await EvaluateAsync(expression);
        return value.ValueKind == JsonValueKind.True;
    }

    public async Task WaitForAsync(string expression, string description, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        string lastError = "";
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                if (await BoolAsync(expression)) return;
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
            }
            await Task.Delay(150);
        }
        throw new TimeoutException($"等待逾時：{description}{(lastError.Length == 0 ? "" : $"（最後錯誤：{lastError}）")}");
    }

    /// <summary>等待全域提示（#toast-message）變成與 previous 不同的非空訊息，回傳新訊息。</summary>
    public async Task<string> WaitToastChangeAsync(string previous, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            string current = await TextAsync("#toast-message");
            if (current.Length > 0 && current != previous) return current;
            await Task.Delay(100);
        }
        throw new TimeoutException($"等待逾時：全域提示未更新（目前 '{await TextAsync("#toast-message")}'）");
    }

    public async Task<string> WaitCaseIdAsync(TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            string name = await TextAsync("#case-display-name");
            var match = System.Text.RegularExpressions.Regex.Match(
                name, "（([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})）");
            if (match.Success) return match.Groups[1].Value;
            await Task.Delay(150);
        }
        throw new TimeoutException($"等待逾時：案件主畫面未顯示案件編號（目前 '{await TextAsync("#case-display-name")}'）");
    }

    public async Task ClickTabAsync(string tabKey)
    {
        await ClickAsync($".tab-btn[data-tab=\"{tabKey}\"]");
        await WaitForAsync($"!document.getElementById('tab-panel-{tabKey}').hidden", $"頁籤 {tabKey} 開啟", TimeSpan.FromSeconds(20));
    }

    /// <summary>狀態驅動點擊：輪詢到元素真的可點擊（存在、未隱藏、未停用、有面積）再送出滑鼠事件。</summary>
    public async Task ClickAsync(string selector, TimeSpan? timeout = null)
    {
        string boxExpression =
            "(() => { const el = document.querySelector(" + JsonSerializer.Serialize(selector) + "); if (!el) return { exists: false }; " +
            "el.scrollIntoView({block:'center', inline:'center'}); const r = el.getBoundingClientRect(); " +
            "const x = r.left + r.width / 2, y = r.top + r.height / 2; const hit = document.elementFromPoint(x, y); " +
            "return { exists: true, x, y, w: r.width, h: r.height, hidden: !!el.hidden, disabled: !!el.disabled, hit: hit === el || el.contains(hit) }; })()";
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(30));
        string last = "尚未觀察";
        while (DateTime.UtcNow < deadline)
        {
            var box = await EvaluateAsync(boxExpression);
            if (box.ValueKind == JsonValueKind.Object && box.TryGetProperty("exists", out var exists) && exists.GetBoolean())
            {
                double width = box.GetProperty("w").GetDouble();
                double height = box.GetProperty("h").GetDouble();
                bool hidden = box.GetProperty("hidden").GetBoolean();
                bool disabled = box.GetProperty("disabled").GetBoolean();
                bool hit = box.GetProperty("hit").GetBoolean();
                last = $"{width}x{height} hidden={hidden} disabled={disabled} hit={hit}";
                if (!hidden && !disabled && hit && width >= 1 && height >= 1)
                {
                    double x = box.GetProperty("x").GetDouble();
                    double y = box.GetProperty("y").GetDouble();
                    await DispatchMouseAsync("mouseMoved", x, y, 0);
                    await DispatchMouseAsync("mousePressed", x, y, 1);
                    await DispatchMouseAsync("mouseReleased", x, y, 1);
                    return;
                }
            }
            await Task.Delay(150);
        }
        throw new TimeoutException($"元素不可點擊：{selector}（最後觀察：{last}）");
    }

    public async Task ReplaceTextAsync(string selector, string text)
    {
        string quotedSelector = JsonSerializer.Serialize(selector);
        bool laidOut = await BoolAsync(
            "(() => { const el = document.querySelector(" + quotedSelector + "); if (!el) return false; " +
            "const r = el.getBoundingClientRect(); return r.width >= 1 && r.height >= 1; })()");
        // 先像使用者一樣點擊欄位；WebView2 在頁籤切換後不一定接受程式化 focus()。
        if (laidOut) await ClickAsync(selector);
        string focusExpression =
            "(() => { const el = document.querySelector(" + quotedSelector + "); if (!el) return false; " +
            "el.focus(); " +
            "if ('value' in el && typeof el.setSelectionRange === 'function') { el.setSelectionRange(0, el.value.length); } " +
            "else { const range = document.createRange(); range.selectNodeContents(el); const sel = getSelection(); sel.removeAllRanges(); sel.addRange(range); } " +
            "return document.activeElement === el; })()";
        if (laidOut && await BoolAsync(focusExpression))
        {
            await SendAsync("Input.insertText", new Dictionary<string, object?> { ["text"] = text });
            return;
        }

        // 後備：直接寫入值並送出 input/change，僅在點擊後仍無法取得焦點時使用。
        string setExpression =
            "(() => { const el = document.querySelector(" + quotedSelector + "); if (!el) return false; " +
            "if ('value' in el) { el.value = " + JsonSerializer.Serialize(text) + "; } else { el.textContent = " + JsonSerializer.Serialize(text) + "; } " +
            "el.dispatchEvent(new Event('input', { bubbles: true })); el.dispatchEvent(new Event('change', { bubbles: true })); " +
            "return ('value' in el) ? el.value === " + JsonSerializer.Serialize(text) + " : el.textContent === " + JsonSerializer.Serialize(text) + "; })()";
        if (!await BoolAsync(setExpression))
        {
            string diag = await EvalTextAsync(
                "(() => { const el = document.querySelector(" + quotedSelector + "); " +
                "return JSON.stringify({ exists: !!el, hidden: el?.hidden, display: el ? getComputedStyle(el).display : null, " +
                "visibility: el ? getComputedStyle(el).visibility : null, disabled: el?.disabled, " +
                "active: document.activeElement?.id || document.activeElement?.tagName, hasFocus: document.hasFocus(), " +
                "egressModalHidden: document.getElementById('modal-egress-preview')?.hidden }); })()");
            throw new InvalidOperationException($"無法寫入輸入元素：{selector}；diag={diag}");
        }
    }

    public async Task SelectAsync(string selector, string value)
    {
        var applied = await EvaluateAsync(
            "(() => { const el = document.querySelector(" + JsonSerializer.Serialize(selector) + "); if (!el) return null; " +
            "el.value = " + JsonSerializer.Serialize(value) + "; el.dispatchEvent(new Event('change', { bubbles: true })); return el.value; })()");
        if (applied.ValueKind != JsonValueKind.String || applied.GetString() != value)
        {
            throw new InvalidOperationException($"無法設定選單 {selector} = {value}");
        }
    }

    private Task DispatchMouseAsync(string type, double x, double y, int clickCount) =>
        SendAsync("Input.dispatchMouseEvent", new Dictionary<string, object?>
        {
            ["type"] = type,
            ["x"] = x,
            ["y"] = y,
            ["button"] = "left",
            ["buttons"] = type == "mousePressed" ? 1 : 0,
            ["clickCount"] = clickCount,
        });

    private async Task SendRawAsync(string payload)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(payload);
        await socket.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
    }

    private async Task<string> ReceiveRawAsync()
    {
        var buffer = new byte[64 * 1024];
        using var stream = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, CancellationToken.None);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                throw new InvalidOperationException("CDP 連線已關閉。");
            }
            stream.Write(buffer, 0, result.Count);
            if (result.EndOfMessage) break;
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static string Truncate(string value, int length) =>
        value.Length <= length ? value : value[..length] + "…";

    public void Dispose()
    {
        try
        {
            if (socket.State == WebSocketState.Open)
            {
                socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None)
                    .GetAwaiter().GetResult();
            }
        }
        catch
        {
            // 程式關閉時連線可能已中斷，忽略。
        }
        socket.Dispose();
    }
}
