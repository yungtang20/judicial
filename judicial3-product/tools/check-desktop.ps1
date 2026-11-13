param(
    [Parameter(Mandatory = $true)][string]$ExePath,
    [int]$TimeoutSeconds = 60
)
$ErrorActionPreference = 'Stop'
try { Add-Type -AssemblyName UIAutomationClient -ErrorAction Stop } catch { throw 'UIAutomationClient unavailable' }
try { Add-Type -AssemblyName UIAutomationTypes -ErrorAction Stop } catch { throw 'UIAutomationTypes unavailable' }
Add-Type @'
using System;
using System.Threading;
public static class CaseFlowProbe {
    [STAThread] public static void WaitSwarmClean() {
        Mutex m = null;
        try { m = Mutex.OpenExisting(@"Local\Judicial3.Development"); m.ReleaseMutex(); m.Dispose(); } catch { }
    }
}
'@ -ErrorAction SilentlyContinue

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

$testDir = Join-Path $env:TEMP ('judicial3-ui-' + [Guid]::NewGuid().ToString('N'))
[System.IO.Directory]::CreateDirectory($testDir) | Out-Null
$env:JUDICIAL3_DEV_DATA_DIRECTORY = $testDir
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = '--force-renderer-accessibility'
$testRoot = [System.IO.Path]::GetFullPath($testDir)

# 斷言只比對自動化名稱：WebView2 把畫面文字掛在子節點上，容器本身的名稱常為空。
function Test-StepMatch($element, $step) {
    if ($step.ContainsKey('Type') -and $element.Current.ControlType.ProgrammaticName -ne "ControlType.$($step.Type)") { return $false }
    $name = $element.Current.Name
    if ([string]::IsNullOrEmpty($name)) { return $false }
    if ($step.ContainsKey('Exact') -and $step.Exact) { return $name -eq $step.Match }
    return $name -like "*$($step.Match)*"
}

function Format-Step($step) {
    $typeName = if ($step.ContainsKey('Type')) { $step.Type } else { 'Any' }
    $modeName = if ($step.ContainsKey('Exact') -and $step.Exact) { '精確' } else { '包含' }
    return "$typeName/$($step.Match)（名稱$modeName）"
}

function Get-ProcessState($p) {
    if (!$p) { return '程序未啟動' }
    try {
        $p.Refresh()
        if ($p.HasExited) { return "程序已結束，代碼 $($p.ExitCode)" }
    } catch { return '程序狀態不明' }
    return '程序仍在執行'
}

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

# 程序提前結束或出現已知阻擋對話框時立即失敗，不讓狀態等待空轉到逾時。
function Assert-ProbeAlive($p) {
    if (!$p) { return }
    try { $p.Refresh() } catch { return }
    if ($p.HasExited) { throw "程式提前結束，代碼 $($p.ExitCode)" }
    $dialog = Find-BlockingDialog $p.Id
    if ($dialog) { throw "程式顯示阻擋對話框「$dialog」，無法繼續自動化" }
}

function Find-StepOnce($p, $step) {
    try {
        $p.Refresh()
        if ($p.HasExited) { return $null }
        $handle = $p.MainWindowHandle
        if ($handle -eq [IntPtr]::Zero) { return $null }
        $root = [System.Windows.Automation.AutomationElement]::FromHandle($handle)
        if (!$root) { return $null }
        $elements = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
        foreach ($element in $elements) {
            # 單一元素失效不應中斷整棵樹的掃描
            try { if (Test-StepMatch $element $step) { return $element } } catch { }
        }
    } catch { }
    return $null
}

function Wait-Step($p, $step, [string]$phase) {
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while ([DateTime]::UtcNow -lt $deadline) {
        Assert-ProbeAlive $p
        $found = Find-StepOnce $p $step
        if ($found) { return $found }
        Start-Sleep -Milliseconds $pollMilliseconds
    }
    throw "$phase 找不到控制項 $(Format-Step $step)（等待 $TimeoutSeconds 秒逾時；$(Get-ProcessState $p)）"
}

# 寫入後以輪詢確認讀回值，取代固定 sleep 的單次讀回。
function Wait-StepValue($p, $step, [string]$phase) {
    $label = Format-Step $step
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    $written = $null
    while ([DateTime]::UtcNow -lt $deadline) {
        Assert-ProbeAlive $p
        $check = Find-StepOnce $p $step
        if ($check) {
            try { $written = $check.GetCurrentPropertyValue([System.Windows.Automation.ValuePattern]::ValueProperty) }
            catch { $written = $null }
        }
        if ($written -eq $step.Value) { return }
        Start-Sleep -Milliseconds $pollMilliseconds
    }
    throw "$phase 寫入 $label 後讀回不符（實際 '$written'）"
}

function Invoke-Probe($p, [array]$steps, [string]$phase) {
    foreach ($step in $steps) {
        $label = Format-Step $step
        if ($step.Use -eq 'Invoke') {
            # 觸發前重新取得「目前」狀態的元素：尋找與觸發之間 WebView2 可能已重繪
            $target = Find-StepOnce $p $step
            if (!$target) { $target = Wait-Step $p $step $phase }
            try { $target.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
            catch { throw "$phase 無法觸發控制項 $label：$($_.Exception.Message)" }
        }
        elseif ($step.Use -eq 'Set') {
            $target = Find-StepOnce $p $step
            if (!$target) { $target = Wait-Step $p $step $phase }
            try { $target.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($step.Value) }
            catch { throw "$phase 無法寫入 $label：$($_.Exception.Message)" }
            Wait-StepValue $p $step $phase
        }
        elseif ($step.Use -eq 'Assert') {
            $null = Wait-Step $p $step $phase
        }
        else { throw "$phase 不支援的步驟類型 $($step.Use)" }
    }
}

# 狀態驅動：等待 app.js 自動開啟案件（loadOverviewCases → selectAndOpenCase）完成，
# case-display-name 會變成「案件名稱（案件編號）」。指定 expectedCaseId 時要求是同一案件。
function Wait-OpenCase($p, [string]$phase, [string]$expectedCaseId = '') {
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while ([DateTime]::UtcNow -lt $deadline) {
        Assert-ProbeAlive $p
        try {
            $p.Refresh()
            $handle = $p.MainWindowHandle
            if ($handle -ne [IntPtr]::Zero) {
                $root = [System.Windows.Automation.AutomationElement]::FromHandle($handle)
                if ($root) {
                    $elements = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
                    foreach ($element in $elements) {
                        try {
                            $name = $element.Current.Name
                            if ([string]::IsNullOrEmpty($name)) { continue }
                            $match = [regex]::Match($name, '（([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})）')
                            if (!$match.Success) { continue }
                            $caseId = $match.Groups[1].Value
                            if ($expectedCaseId -and $caseId -ne $expectedCaseId) { continue }
                            return $caseId
                        } catch { }
                    }
                }
            }
        } catch { }
        Start-Sleep -Milliseconds $pollMilliseconds
    }
    $hint = if ($expectedCaseId) { "未自動開啟案件 $expectedCaseId" } else { '案件主畫面未自動開啟' }
    throw "$phase $hint（等待 $TimeoutSeconds 秒逾時；$(Get-ProcessState $p)）"
}

function Wait-NoDesktopProcess([string]$failureMessage) {
    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    while ([DateTime]::UtcNow -lt $deadline) {
        $procs = Get-Process -Name 'Judicial3.Desktop' -ErrorAction SilentlyContinue
        if (!$procs) { return }
        Start-Sleep -Milliseconds $pollMilliseconds
    }
    throw $failureMessage
}

function Start-Probe {
    $p = Start-Process -FilePath $exe -PassThru
    # 就緒＝第一個可操作控制項出現且可用（狀態驅動；取代固定 sleep 與單次 20 秒上限）
    $null = Wait-Step $p @{ Type = 'Button'; Match = '建立案件' } 'WebView2 就緒檢查'
    return $p
}

function Stop-Probe($p) {
    if (!$p) { return }
    try {
        if (!$p.HasExited) {
            $p.CloseMainWindow() | Out-Null
            if (!$p.WaitForExit(10000)) {
                $p.Kill()
                $p.WaitForExit(10000) | Out-Null
            }
        }
    } catch { }
    # 狀態驅動：確認程序真的都結束了，單一實例鎖 Local\Judicial3.Development 才會釋放。
    Wait-NoDesktopProcess '桌面程序未在時限內結束，單一實例鎖可能仍被佔用'
}

$seqCreate = @(
    @{ Type = 'Button'; Match = '建立案件'; Use = 'Invoke' },
    @{ Type = 'Button'; Match = '建立'; Exact = $true; Use = 'Invoke' }
)
$seqSource = @(
    @{ Type = 'Edit'; Match = '案情輸入'; Use = 'Set'; Value = '僅供 UI 驗證的虛構來源 123' },
    @{ Type = 'Button'; Match = '保存案情'; Use = 'Invoke' },
    @{ Match = '僅供 UI 驗證的虛構來源 123'; Use = 'Assert' },
    @{ Type = 'Edit'; Match = '案情輸入'; Use = 'Set'; Value = '新的虛構補充陳述' },
    @{ Type = 'Button'; Match = '保存案情'; Use = 'Invoke' },
    @{ Match = '新的虛構補充陳述'; Use = 'Assert' },
    @{ Type = 'Button'; Match = '詢問與筆錄'; Use = 'Invoke' },
    @{ Type = 'Edit'; Match = '虛構姓名'; Use = 'Set'; Value = '虛構姓名' },
    @{ Type = 'Button'; Match = '加入人物'; Use = 'Invoke' },
    @{ Match = '虛構姓名｜角色='; Use = 'Assert' }
)
$seqVerify = @(
    @{ Match = '僅供 UI 驗證的虛構來源 123'; Use = 'Assert' }
)

$exitCode = 0
$p = $null
try {
    # 啟動前清乾淨：殘留程序會佔住單一實例鎖，讓下一次啟動只顯示 MessageBox 而逾時。
    Get-Process -Name 'Judicial3.Desktop' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Wait-NoDesktopProcess '無法結束前次桌面程序，單一實例鎖可能仍被佔用'

    $p = Start-Probe
    Invoke-Probe $p $seqCreate '第一輪'

    # 建案完成後先等案件主畫面開啟（保存案情／加入人物都需要已開啟的案件）
    $caseId = Wait-OpenCase $p '第一輪'
    Invoke-Probe $p $seqSource '第一輪'

    Stop-Probe $p
    $p = $null

    $p = Start-Probe
    # 案件總覽已移除：重啟後自動開啟最近案件，因此等待「同一個案件」出現後再驗證讀回，
    # 不點擊已不存在的「開啟」按鈕（現行 UI 只有「開啟資料夾」會命中舊的包含比對）。
    $null = Wait-OpenCase $p '第二輪' $caseId
    Invoke-Probe $p $seqVerify '第二輪'

    Write-Output 'PASS: 透過桌面 UI 建立虛構案件、追加來源、加入虛構人物，並於重啟後讀回'
    Write-Output "資料庫：$testRoot\development.sqlite3"
    Write-Output "案件：$caseId"
}
catch {
    $exitCode = 1
    Write-Output "FAIL: $($_.Exception.Message)"
}
finally {
    try { Stop-Probe $p } catch { Write-Output "WARN: 清理程序失敗：$($_.Exception.Message)" }
    Remove-Item Env:JUDICIAL3_DEV_DATA_DIRECTORY -ErrorAction SilentlyContinue
    Remove-Item Env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS -ErrorAction SilentlyContinue
    Get-Process -Name 'Judicial3.Desktop' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
}
exit $exitCode
