using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace Judicial3.L0Check;

public static class Program
{
    public static int Main(string[] args)
    {
        string repoRoot = FindRepoRoot();
        Directory.SetCurrentDirectory(repoRoot);

        Console.OutputEncoding = Encoding.UTF8;
        var results = new List<(string Name, bool Pass, string Detail)>();

        // --- L0-1: 案件建立、來源追加、顯示、重開啟持久化（UiHarness） ---
        // 先清理殘留的 Desktop 程序，避免互斥體導致啟動失敗。
        foreach (var p in Process.GetProcessesByName("Judicial3.Desktop"))
        {
            try { p.Kill(); p.WaitForExit(2000); } catch { }
        }
        Thread.Sleep(800);

        var harnessResult = RunExe(
            "tools/Judicial3.UiHarness/Judicial3.UiHarness.csproj",
            "L0-1 建立案件、來源追加、顯示、重開啟持久化");
        results.Add(harnessResult);

        // --- L0-2: Word .docx 產生與讀取 ---
        var wordResult = RunExe(
            "tools/Judicial3.L0WordCheck/Judicial3.L0WordCheck.csproj",
            "L0-2 產生及讀取測試 Word 文件 (Open XML SDK)");
        results.Add(wordResult);

        // --- L0-3/L0-4: DPAPI 與 AI 客戶端測試（執行整個 Ai.Tests） ---
        var aiResult = RunDotnetTest(
            "tests/Judicial3.Ai.Tests/Judicial3.Ai.Tests.csproj",
            "L0-3/L0-4 DPAPI 與 AI 客戶端測試 (Judicial3.Ai.Tests)",
            null);
        results.Add(aiResult);

        // --- L0-5: 無非預期的 HTTP 監聽埠（程式碼無 HttpListener） ---
        results.Add(CheckNoHttpListener());

        PrintReport(results);
        return results.All(r => r.Pass) ? 0 : 1;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Judicial3.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("找不到 repo 根目錄（缺少 Judicial3.sln）。");
    }

    private static (string Name, bool Pass, string Detail) RunExe(string projectPath, string name)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = @"C:\Program Files\dotnet\dotnet.exe",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                WorkingDirectory = Directory.GetCurrentDirectory()
            };
            psi.ArgumentList.Add("run");
            psi.ArgumentList.Add("--project");
            psi.ArgumentList.Add(projectPath);
            psi.ArgumentList.Add("--nologo");

            using var proc = Process.Start(psi) ?? throw new InvalidOperationException("無法啟動 " + projectPath);
            string output = proc.StandardOutput.ReadToEnd();
            string errors = proc.StandardError.ReadToEnd();
            proc.WaitForExit(120_000);
            bool pass = proc.ExitCode == 0;
            return (name, pass, pass ? "PASS" : $"FAIL (exit={proc.ExitCode}) :: {Trim(output + errors)}");
        }
        catch (Exception ex)
        {
            return (name, false, $"FAIL (exception): {ex.Message}");
        }
    }

    private static (string Name, bool Pass, string Detail) RunDotnetTest(string projectPath, string name, string? filter)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = @"C:\Program Files\dotnet\dotnet.exe",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                WorkingDirectory = Directory.GetCurrentDirectory()
            };
            psi.ArgumentList.Add("test");
            psi.ArgumentList.Add(projectPath);
            if (!string.IsNullOrWhiteSpace(filter))
            {
                psi.ArgumentList.Add("--filter");
                psi.ArgumentList.Add(filter);
            }

            using var proc = Process.Start(psi) ?? throw new InvalidOperationException("無法啟動 " + projectPath);
            string output = proc.StandardOutput.ReadToEnd();
            string errors = proc.StandardError.ReadToEnd();
            proc.WaitForExit(180_000);
            bool pass = proc.ExitCode == 0;
            string detail = pass ? "PASS" : $"FAIL (exit={proc.ExitCode})";
            detail += " :: stdout=" + Trim(output);
            detail += " :: stderr=" + Trim(errors);
            return (name, pass, detail);
        }
        catch (Exception ex)
        {
            return (name, false, $"FAIL (exception): {ex.Message}");
        }
    }

    private static (string Name, bool Pass, string Detail) CheckNoHttpListener()
    {
        // 靜態檢查：src 目錄下不得出現入站 HTTP 監聽程式碼
        var srcDir = Path.Combine(Directory.GetCurrentDirectory(), "src");
        bool codeHasListener = false;
        if (Directory.Exists(srcDir))
        {
            foreach (var file in Directory.GetFiles(srcDir, "*.cs", SearchOption.AllDirectories))
            {
                var content = File.ReadAllText(file);
                if (content.Contains("HttpListener") || content.Contains("Kestrel") ||
                    content.Contains("WebHost.CreateDefaultBuilder") || content.Contains("UrlAcl"))
                {
                    codeHasListener = true;
                    break;
                }
            }
        }

        // 執行期埠快照：僅計數 LISTENING 埠數，不輸出詳細內容
        int listeningCount = 0;
        try
        {
            var netstatPsi = new ProcessStartInfo
            {
                FileName = "netstat",
                Arguments = "-ano",
                RedirectStandardOutput = true,
                UseShellExecute = false,
            };
            using var netstat = Process.Start(netstatPsi);
            string? snapshot = netstat?.StandardOutput.ReadToEnd() ?? "";
            foreach (var line in snapshot.Split('\n'))
                if (line.Contains("LISTENING")) listeningCount++;
        }
        catch { listeningCount = -1; }

        bool pass = !codeHasListener;
        return ("L0-5 無非預期的 HTTP 監聽埠", pass,
            pass ? "PASS (程式碼無入站 HTTP 監聽；執行期快照 " + (listeningCount < 0 ? "N/A" : listeningCount + " 個 LISTENING 埠") + ")"
                 : "FAIL (程式碼偵測到入站 HTTP 監聽)");
    }

    private static string Trim(string s) => s.Length > 2000 ? s[..2000] + "…" : s;

    private static void PrintReport(List<(string Name, bool Pass, string Detail)> results)
    {
        Console.WriteLine("===== Judicial3 L0 檢查報告 =====");
        Console.WriteLine($"執行時間：{DateTimeOffset.Now:yyyy/MM/dd HH:mm:ss}");
        Console.WriteLine();
        foreach (var r in results)
        {
            Console.WriteLine($"[{ (r.Pass ? "PASS" : "FAIL") }] {r.Name}");
            Console.WriteLine($"      {r.Detail}");
        }
        Console.WriteLine();
        Console.WriteLine(results.All(r => r.Pass)
            ? "結果：全部 L0 檢查通過"
            : "結果：有失敗項目，請參考上述細節。");
    }
}
