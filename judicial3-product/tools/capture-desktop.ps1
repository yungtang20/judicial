param(
    [Parameter(Mandatory = $true)][string]$ExePath,
    [Parameter(Mandatory = $true)][string]$OutputPath,
    [int]$TimeoutSeconds = 60
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
try { Add-Type -AssemblyName UIAutomationClient -ErrorAction Stop } catch { throw 'UIAutomationClient unavailable' }
try { Add-Type -AssemblyName UIAutomationTypes -ErrorAction Stop } catch { throw 'UIAutomationTypes unavailable' }
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class Judicial3WindowCapture {
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
}
'@

# 所有等待都是狀態驅動（輪詢目標狀態）；這裡只定義輪詢間隔，不用固定 sleep 當作等待手段。
$pollMilliseconds = 150

# 產品以 MessageBox 回報的阻擋情境（src/Judicial3.Desktop/Program.cs）：
#   「Judicial3 開發測試版」＝單一實例鎖 Local\Judicial3.Development 已被佔用
#   「啟動失敗」＝資料庫或 WebView2 初始化失敗
$blockingCaptions = @('Judicial3 開發測試版', '啟動失敗')

# 負向情境 fail-closed：指定的程式不存在時直接 exit=1，且不得改用其他路徑。
if (!(Test-Path -LiteralPath $ExePath -PathType Leaf)) {
    Write-Output "FAIL: 找不到桌面程式：$ExePath"
    exit 1
}
$exe = (Resolve-Path -LiteralPath $ExePath).Path
if (Test-Path -LiteralPath $OutputPath) { throw '輸出檔已存在，不覆蓋。' }

function Find-BlockingDialog([int]$processId) {
    try {
        $windows = [System.Windows.Automation.AutomationElement]::RootElement.FindAll(
            [System.Windows.Automation.TreeScope]::Children,
            [System.Windows.Automation.Condition]::TrueCondition)
    } catch { return $null }

    foreach ($window in $windows) {
        try {
            if ($window.Current.ProcessId -ne $processId) { continue }
            if ($window.Current.ControlType.ProgrammaticName -ne 'ControlType.Window') { continue }
            if ($window.Current.IsOffscreen) { continue }
            $caption = $window.Current.Name
            if ($blockingCaptions -notcontains $caption) { continue }
            $message = $null
            foreach ($child in $window.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)) {
                if ($child.Current.ControlType.ProgrammaticName -eq 'ControlType.Text' -and $child.Current.Name) { $message = $child.Current.Name; break }
            }
            if ($message) { return "$caption：$message" }
            return $caption
        } catch { }
    }
    return $null
}

# 狀態驅動：等主視窗出現且 WebView2 內容已渲染（與 check-desktop 同一就緒條件），
# 取代固定 Start-Sleep -Seconds 8；程式提前結束或出現已知 MessageBox 立即失敗。
function Wait-MainWindowReady($p) {
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while ([DateTime]::UtcNow -lt $deadline) {
        $p.Refresh()
        if ($p.HasExited) { throw "程式提前結束，代碼 $($p.ExitCode)" }
        $dialog = Find-BlockingDialog $p.Id
        if ($dialog) { throw "程式顯示阻擋對話框「$dialog」，不進行截圖" }
        if ($p.MainWindowHandle -ne [IntPtr]::Zero) {
            $root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
            if ($root) {
                $elements = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
                foreach ($element in $elements) {
                    try {
                        if ($element.Current.ControlType.ProgrammaticName -eq 'ControlType.Button' -and $element.Current.Name -like '*建立案件*') {
                            return $p.MainWindowHandle
                        }
                    } catch { }
                }
            }
        }
        Start-Sleep -Milliseconds $pollMilliseconds
    }
    throw "WebView2 內容未在 $TimeoutSeconds 秒內就緒（或找不到程式視窗）"
}

$p = Start-Process -FilePath $exe -PassThru
try {
    $handle = Wait-MainWindowReady $p
    $rect = New-Object Judicial3WindowCapture+Rect
    if (![Judicial3WindowCapture]::GetWindowRect($handle, [ref]$rect)) { throw '無法讀取視窗尺寸。' }
    $bitmap = [System.Drawing.Bitmap]::new($rect.Right - $rect.Left, $rect.Bottom - $rect.Top)
    try {
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        try {
            $dc = $graphics.GetHdc()
            try { if (![Judicial3WindowCapture]::PrintWindow($handle, $dc, 2)) { throw '視窗截圖失敗。' } }
            finally { $graphics.ReleaseHdc($dc) }
            $bitmap.Save([System.IO.Path]::GetFullPath($OutputPath), [System.Drawing.Imaging.ImageFormat]::Png)
        } finally { $graphics.Dispose() }
    } finally { $bitmap.Dispose() }
    Write-Output "Screenshot: $OutputPath"
} finally {
    if (!$p.HasExited) { $p.CloseMainWindow() | Out-Null; if (!$p.WaitForExit(10000)) { Stop-Process -Id $p.Id } }
}
