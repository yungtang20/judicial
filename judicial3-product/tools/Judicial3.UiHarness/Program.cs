using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Automation;

namespace Judicial3.UiHarness;

/// <summary>
/// UIA 驅動的桌面 UI 驗證：建案 → 追加來源 → 渲染 → 重啟後讀回持久化。
/// 所有等待都是狀態驅動（輪詢目標狀態），不以固定 sleep 當作等待手段；
/// 任何失敗（含指定的 EXE 不存在）都以 exit code 1 結束（fail-closed）。
/// </summary>
public static class Program
{
    // 產品以 MessageBox 回報的阻擋情境（src/Judicial3.Desktop/Program.cs）：
    //   標題「Judicial3 開發測試版」＝單一實例鎖 Local\Judicial3.Development 已被佔用
    //   標題「啟動失敗」＝資料庫或 WebView2 初始化失敗
    private static readonly string[] BlockingDialogCaptions = ["Judicial3 開發測試版", "啟動失敗"];

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(150);

    // 狀態驅動等待的上限；只在狀態真的沒有達成時才會用到。
    // 冷啟動（.NET 載入、WebView2 首次建立 user data folder）可明顯超過 20 秒，故給足餘裕。
    private static readonly TimeSpan ReadyTimeout = ReadTimeout("JUDICIAL3_UI_READY_TIMEOUT_MS", 90_000);
    private static readonly TimeSpan ActionTimeout = ReadTimeout("JUDICIAL3_UI_ACTION_TIMEOUT_MS", 30_000);

    private static readonly Regex CaseDisplayPattern = new(
        "（([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})）",
        RegexOptions.Compiled);

    private const string SourceText = "僅供 UI 驗證的虛構來源 123";

    [STAThread]
    public static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        try
        {
            // 票 06：Phase 3 退出條件 E2E（--phase3-e2e）；票 07：Phase 4 退出條件 E2E（--phase4-e2e）；
            // 預設仍為既有的 UI 持久化 harness。
            if (Array.IndexOf(args, "--network-monitor-self-test") >= 0) return NetworkMonitorSelfTest.Run();
            if (Array.IndexOf(args, "--offline-research-e2e") >= 0) return OfflineResearchE2E.Run(args);
            if (Array.IndexOf(args, "--loop4-eval") >= 0) return Loop4Evaluation.Run(args);
            if (Array.IndexOf(args, "--candidate-selection-eval") >= 0) return CandidateSelectionEvaluation.Run(args);
            if (Array.IndexOf(args, "--phase3-e2e") >= 0) return Phase3E2E.Run(args);
            if (Array.IndexOf(args, "--phase4-e2e") >= 0) return Phase4E2E.Run(args);
            return Run(args);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[失敗] {ex.Message}");
            return 1;
        }
    }

    private static int Run(string[] args)
    {
        string desktopExe = ResolveDesktopExe(args);
        EnsureNoDesktopProcess();

        string testDir = Path.Combine(Path.GetTempPath(), "judicial3-ui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(testDir);
        Console.WriteLine($"測試資料夾：{testDir}");

        string caseId;
        using (var proc = StartDesktop(desktopExe, testDir))
        {
            try
            {
                WaitForReady(proc);

                Console.WriteLine("1. 點擊「建立案件」打開彈窗...");
                Invoke(proc, e => IsButton(e) && NameOf(e).Contains("建立案件", StringComparison.Ordinal), "「建立案件」按鈕");

                Console.WriteLine("2. 等待彈窗出現後點擊「建立」...");
                Invoke(
                    proc,
                    e => IsButton(e) && (NameOf(e) == "建立" || AutomationIdOf(e) == "btn-submit-create-case"),
                    "彈窗「建立」按鈕");

                Console.WriteLine("3. 等待案件工作台自動開啟...");
                caseId = WaitForCaseDisplay(proc, expectedCaseId: null, ReadyTimeout);
                Console.WriteLine($"   案件編號：{caseId}");

                Console.WriteLine("4. 以 ValuePattern.SetValue 寫入來源文字...");
                SetValueAndVerify(proc, IsSourceTextarea, SourceText, "「案情輸入」文字框");

                Console.WriteLine("5. 點擊「保存案情」並等待來源渲染...");
                Invoke(proc, e => IsButton(e) && NameOf(e).Contains("保存案情", StringComparison.Ordinal), "「保存案情」按鈕");
                WaitForElement(
                    proc,
                    $"來源列表未顯示「{SourceText}」",
                    ActionTimeout,
                    e => NameOf(e).Contains(SourceText, StringComparison.Ordinal));
                Console.WriteLine("[成功] 來源紀錄已新增並顯示於案件工作台。");

                Console.WriteLine("6. 關閉程式，準備重開驗證持久化...");
            }
            finally
            {
                CloseCleanly(proc);
            }
        }

        using (var proc2 = StartDesktop(desktopExe, testDir))
        {
            try
            {
                WaitForReady(proc2);

                Console.WriteLine("7. 等待重啟後自動開啟同一案件並讀回來源...");
                // 案件總覽已移除：app.js 啟動時自動開啟最近案件（loadOverviewCases → selectAndOpenCase），
                // 因此改為狀態驅動等待「同一案件」出現後再驗證讀回，不點擊不存在的按鈕。
                WaitForCaseDisplay(proc2, caseId, ReadyTimeout);
                WaitForElement(
                    proc2,
                    $"重啟後未讀回來源「{SourceText}」",
                    ActionTimeout,
                    e => NameOf(e).Contains(SourceText, StringComparison.Ordinal));
                Console.WriteLine("[成功] 來源紀錄已新增、顯示，且重開啟後仍可讀取。");
            }
            finally
            {
                CloseCleanly(proc2);
            }
        }

        Console.WriteLine($"資料庫：{Path.Combine(testDir, "development.sqlite3")}");
        Console.WriteLine($"案件：{caseId}");
        return 0;
    }

    // ---- 狀態驅動等待 ----------------------------------------------------

    private static T WaitFor<T>(Process proc, Func<T?> probe, string description, TimeSpan timeout)
        where T : class
    {
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < timeout)
        {
            ThrowIfBlocked(proc);
            T? value = probe();
            if (value != null) return value;
            Thread.Sleep(PollInterval);
        }
        throw new TimeoutException($"{description}（等待 {timeout.TotalSeconds:0} 秒逾時；{ProcessState(proc)}）");
    }

    private static AutomationElement WaitForElement(
        Process proc,
        string description,
        TimeSpan timeout,
        Func<AutomationElement, bool> predicate)
        => WaitFor(proc, () => ProbeElement(proc, predicate), description, timeout);

    /// <summary>等待案件主畫面顯示「名稱（案件編號）」；expectedCaseId 非 null 時要求同一案件。</summary>
    private static string WaitForCaseDisplay(Process proc, string? expectedCaseId, TimeSpan timeout)
    {
        string description = expectedCaseId == null
            ? "案件工作台未開啟（case-display-name 未顯示『名稱（案件編號）』）"
            : $"重啟後未自動開啟案件 {expectedCaseId}";
        return WaitFor(proc, () => ProbeCaseId(proc, expectedCaseId), description, timeout);
    }

    private static void WaitForReady(Process proc) => WaitForElement(
        proc,
        "「建立案件」按鈕未出現或無法點擊（WebView2 內容未就緒）",
        ReadyTimeout,
        e => IsButton(e) && e.Current.IsEnabled && NameOf(e).Contains("建立案件", StringComparison.Ordinal));

    private static AutomationElement? ProbeElement(Process proc, Func<AutomationElement, bool> predicate)
    {
        try
        {
            proc.Refresh();
            if (proc.HasExited) return null;
            IntPtr handle = proc.MainWindowHandle;
            if (handle == IntPtr.Zero) return null;
            AutomationElement? root = AutomationElement.FromHandle(handle);
            return root == null ? null : FindDescendant(root, predicate);
        }
        catch
        {
            return null;
        }
    }

    private static string? ProbeCaseId(Process proc, string? expectedCaseId)
    {
        AutomationElement? element = ProbeElement(proc, e =>
        {
            Match match = CaseDisplayPattern.Match(NameOf(e));
            return match.Success &&
                   (expectedCaseId == null ||
                    string.Equals(match.Groups[1].Value, expectedCaseId, StringComparison.OrdinalIgnoreCase));
        });
        return element == null ? null : CaseDisplayPattern.Match(NameOf(element)).Groups[1].Value;
    }

    private static void Invoke(Process proc, Func<AutomationElement, bool> predicate, string description)
    {
        AutomationElement element = WaitForElement(proc, $"找不到{description}", ActionTimeout, predicate);
        if (!element.TryGetCurrentPattern(InvokePattern.Pattern, out object? pattern))
        {
            throw new InvalidOperationException(
                $"{description} 未提供 InvokePattern；不以滑鼠座標點擊代替（避免點到其他控制項而掩蓋缺陷）。");
        }
        ((InvokePattern)pattern).Invoke();
    }

    private static void SetValueAndVerify(
        Process proc,
        Func<AutomationElement, bool> predicate,
        string value,
        string description)
    {
        AutomationElement element = WaitForElement(proc, $"找不到{description}", ActionTimeout, predicate);
        if (!element.TryGetCurrentPattern(ValuePattern.Pattern, out object? pattern))
        {
            throw new InvalidOperationException($"{description} 不支援 ValuePattern。");
        }
        ((ValuePattern)pattern).SetValue(value);

        string actual = string.Empty;
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < ActionTimeout)
        {
            ThrowIfBlocked(proc);
            actual = ReadValue(ProbeElement(proc, predicate));
            if (actual.Contains(value, StringComparison.Ordinal)) return;
            Thread.Sleep(PollInterval);
        }
        throw new InvalidOperationException($"寫入{description}後讀回不符（預期含 '{value}'，實際 '{actual}'）。");
    }

    // ---- 程序生命週期 ---------------------------------------------------

    private static string ResolveDesktopExe(string[] args)
    {
        if (args.Length > 0 && !File.Exists(args[0]))
        {
            // 明確指定卻不存在時 fail-closed：不得改用搜尋到的其他 EXE。
            throw new FileNotFoundException($"找不到指定的桌面程式：{args[0]}");
        }
        if (args.Length > 0)
        {
            return Path.GetFullPath(args[0]);
        }

        var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
        while (dir != null)
        {
            string candidate = Path.Combine(
                dir.FullName, "src", "Judicial3.Desktop", "bin", "Debug", "net10.0-windows", "Judicial3.Desktop.exe");
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }

        throw new FileNotFoundException("找不到 Judicial3.Desktop.exe，請先建置，或以第一個參數指定路徑。");
    }

    private static Process StartDesktop(string exePath, string dataDir)
    {
        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            UseShellExecute = false
        };
        psi.Environment["JUDICIAL3_DEV_DATA_DIRECTORY"] = dataDir;
        psi.Environment["WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS"] = "--force-renderer-accessibility";

        return Process.Start(psi) ?? throw new InvalidOperationException("無法啟動桌面程序。");
    }

    internal static void EnsureNoDesktopProcess()
    {
        if (DesktopProcessCount() != 0)
            throw new InvalidOperationException("[ACTIVE_DESKTOP] 偵測到已執行的桌面程式；為保護現有工作，測試不會啟動或終止該程序。");
    }

    internal static void CloseCleanly(Process proc)
    {
        try
        {
            if (!proc.HasExited)
            {
                proc.CloseMainWindow();
                if (!proc.WaitForExit(10_000))
                {
                    proc.Kill();
                    proc.WaitForExit(10_000);
                }
            }
        }
        catch
        {
        }
        // 狀態驅動：確認桌面程序真的都結束了，單一實例鎖 Local\Judicial3.Development 才會釋放。
        WaitForNoDesktopProcess(TimeSpan.FromSeconds(30), "桌面程序未在時限內結束，單一實例鎖可能仍被佔用。");
    }

    internal static void WaitForNoDesktopProcess(TimeSpan timeout, string failureMessage)
    {
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < timeout)
        {
            if (DesktopProcessCount() == 0) return;
            Thread.Sleep(PollInterval);
        }
        throw new InvalidOperationException(failureMessage);
    }

    private static int DesktopProcessCount()
    {
        try
        {
            Process[] processes = Process.GetProcessesByName("Judicial3.Desktop");
            int count = processes.Length;
            foreach (Process process in processes) process.Dispose();
            return count;
        }
        catch
        {
            return 1;
        }
    }

    // ---- 失敗早期偵測 ---------------------------------------------------

    /// <summary>程序提前結束或出現已知阻擋對話框時立即失敗，不讓狀態等待空轉到逾時。</summary>
    private static void ThrowIfBlocked(Process proc)
    {
        try
        {
            proc.Refresh();
            if (proc.HasExited)
            {
                throw new InvalidOperationException($"程式提前結束，代碼 {proc.ExitCode}。");
            }
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch
        {
        }

        string? dialog = FindBlockingDialog(proc.Id);
        if (dialog != null)
        {
            throw new InvalidOperationException($"程式顯示阻擋對話框「{dialog}」，無法繼續自動化。");
        }
    }

    private static string? FindBlockingDialog(int processId)
    {
        AutomationElementCollection windows;
        try
        {
            windows = AutomationElement.RootElement.FindAll(TreeScope.Children, Condition.TrueCondition);
        }
        catch
        {
            return null;
        }

        foreach (AutomationElement window in windows)
        {
            try
            {
                if (window.Current.ProcessId != processId) continue;
                if (window.Current.ControlType != ControlType.Window) continue;
                if (window.Current.IsOffscreen) continue;
                string caption = NameOf(window);
                if (Array.IndexOf(BlockingDialogCaptions, caption) < 0) continue;

                AutomationElement? text = FindDescendant(
                    window, e => e.Current.ControlType == ControlType.Text && NameOf(e).Length > 0);
                string message = text == null ? string.Empty : NameOf(text);
                return message.Length > 0 ? $"{caption}：{message}" : caption;
            }
            catch
            {
            }
        }
        return null;
    }

    private static string ProcessState(Process proc)
    {
        try
        {
            proc.Refresh();
            return proc.HasExited ? $"程序已結束，代碼 {proc.ExitCode}" : "程序仍在執行";
        }
        catch
        {
            return "程序狀態不明";
        }
    }

    // ---- UIA 存取 -------------------------------------------------------

    private static AutomationElement? FindDescendant(
        AutomationElement parent,
        Func<AutomationElement, bool> predicate)
    {
        AutomationElementCollection children;
        try
        {
            children = parent.FindAll(TreeScope.Descendants, Condition.TrueCondition);
        }
        catch
        {
            return null;
        }

        foreach (AutomationElement child in children)
        {
            try
            {
                if (predicate(child)) return child;
            }
            catch
            {
            }
        }
        return null;
    }

    private static bool IsButton(AutomationElement element)
    {
        try
        {
            return element.Current.ControlType == ControlType.Button;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsSourceTextarea(AutomationElement element)
    {
        try
        {
            return element.Current.ControlType == ControlType.Edit &&
                   (NameOf(element).Contains("案情輸入", StringComparison.Ordinal) ||
                    AutomationIdOf(element) == "source-text");
        }
        catch
        {
            return false;
        }
    }

    private static string NameOf(AutomationElement element)
    {
        try
        {
            return element.Current.Name ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string AutomationIdOf(AutomationElement element)
    {
        try
        {
            return element.Current.AutomationId ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string ReadValue(AutomationElement? element)
    {
        if (element == null) return string.Empty;
        try
        {
            return element.GetCurrentPropertyValue(ValuePatternIdentifiers.ValueProperty) as string ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static TimeSpan ReadTimeout(string variable, int defaultMilliseconds)
    {
        string? configured = Environment.GetEnvironmentVariable(variable);
        return int.TryParse(configured, out int milliseconds) && milliseconds > 0
            ? TimeSpan.FromMilliseconds(milliseconds)
            : TimeSpan.FromMilliseconds(defaultMilliseconds);
    }
}
