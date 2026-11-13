param(
    [string]$Dotnet = 'dotnet',
    [Parameter(Mandatory = $true)][string]$EvidenceDirectory,
    [string]$DesktopFolder,
    [int]$TimeoutSeconds = 120,
    [switch]$KeepPublishedFolder
)
# 票 07 零安裝驗收（公司機禁裝軟體；PLAN_v8.1 §7、DEPLOYMENT_FACTS §4）：
# self-contained 資料夾版發行包的可攜性清單。
#   1. 發行包結構、self-contained 執行階段（includedFrameworks）與 SHA-256 清單
#   2. 資料夾版在無安裝動作下直接執行：本機 HTML 經 WebView2 虛擬主機載入
#   3. 執行期間主程序無入站 TCP 監聽（UDP／子程序另列未驗證）
#   4. DPAPI 本機往返：PowerShell 基準、發行包程式載入與發行包程式儲存兩個方向
# 所有等待皆為狀態驅動（輪詢目標狀態），不以固定 sleep 當作等待手段；
# 任何硬性項目失敗即以結束碼 1 結束（fail-closed），並且不覆寫既有證據目錄。
$ErrorActionPreference = 'Stop'

if ($PSVersionTable.PSVersion.Major -lt 7) { throw '需要 PowerShell 7 以上。' }
try { Add-Type -AssemblyName UIAutomationClient -ErrorAction Stop } catch { throw 'UIAutomationClient unavailable' }
try { Add-Type -AssemblyName UIAutomationTypes -ErrorAction Stop } catch { throw 'UIAutomationTypes unavailable' }
try { Add-Type -AssemblyName System.Windows.Forms -ErrorAction Stop } catch { }

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
if (Test-Path -LiteralPath $EvidenceDirectory) { throw "證據目錄已存在，拒絕覆寫：$EvidenceDirectory" }
New-Item -ItemType Directory -Path $EvidenceDirectory -ErrorAction Stop | Out-Null
$evidence = (Resolve-Path -LiteralPath $EvidenceDirectory).Path

$checks = [System.Collections.Generic.List[object]]::new()
$notVerified = [System.Collections.Generic.List[string]]::new()
$pollMilliseconds = 150
$blockingCaptions = @('Judicial3 開發測試版', '啟動失敗')
$publishedHere = $null
$desktop = $null
$desktopExe = $null
$dataDirectory = $null
$listenerLines = @()
$dpapiFacts = [ordered]@{}
$webView2Facts = [ordered]@{}
$manifestFacts = [ordered]@{}

function Add-Check([string]$id, [string]$description, [bool]$pass, [string]$detail) {
    $checks.Add([ordered]@{ id = $id; description = $description; pass = $pass; detail = $detail })
    $label = if ($pass) { 'PASS' } else { 'FAIL' }
    Write-Output ("$label $id $description — $detail")
}
function Test-Step([string]$id, [string]$description, [scriptblock]$probe) {
    try { Add-Check $id $description $true ([string](& $probe)) }
    catch { Add-Check $id $description $false ($_.Exception.GetType().Name + ': ' + $_.Exception.Message) }
}

# ---- UIA 輔助（狀態驅動；與 tools/check-desktop.ps1 同慣例）--------------
function Test-StepMatch($element, $step) {
    if ($step.ContainsKey('Type') -and $element.Current.ControlType.ProgrammaticName -ne "ControlType.$($step.Type)") { return $false }
    $name = $element.Current.Name
    if ([string]::IsNullOrEmpty($name)) { return $false }
    if ($step.ContainsKey('Exact') -and $step.Exact) { return $name -eq $step.Match }
    return $name -like "*$($step.Match)*"
}
function Format-Step($step) {
    $typeName = if ($step.ContainsKey('Type')) { $step.Type } else { 'Any' }
    return "$typeName/$($step.Match)"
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
function Assert-ProbeAlive($p) {
    if (!$p) { return }
    try { $p.Refresh() } catch { return }
    if ($p.HasExited) { throw "程式提前結束，代碼 $($p.ExitCode)" }
    $dialog = Find-BlockingDialog $p.Id
    if ($dialog) { throw "程式顯示阻擋對話框「$dialog」" }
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
function Wait-StepValue($p, $step, [string]$phase) {
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    $written = $null
    while ([DateTime]::UtcNow -lt $deadline) {
        Assert-ProbeAlive $p
        $check = Find-StepOnce $p $step
        if ($check) {
            try { $written = $check.GetCurrentPropertyValue([System.Windows.Automation.ValuePattern]::ValueProperty) } catch { $written = $null }
        }
        if ($written -eq $step.Value) { return }
        Start-Sleep -Milliseconds $pollMilliseconds
    }
    throw "$phase 寫入 $(Format-Step $step) 後讀回不符（實際 '$written'）"
}
function Invoke-Probe($p, [array]$steps, [string]$phase) {
    foreach ($step in $steps) {
        $label = Format-Step $step
        if ($step.Use -eq 'Invoke') {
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
function Wait-Named($p, [string]$match, [string]$phase) {
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while ([DateTime]::UtcNow -lt $deadline) {
        Assert-ProbeAlive $p
        $found = Find-StepOnce $p @{ Match = $match }
        if ($found) { return $found.Current.Name }
        Start-Sleep -Milliseconds $pollMilliseconds
    }
    throw "$phase 未出現包含「$match」的畫面內容（等待 $TimeoutSeconds 秒逾時；$(Get-ProcessState $p)）"
}
function Set-SecretField($p, [string]$ariaLabel, [string]$value, [switch]$ForceKeyboard) {
    $step = @{ Type = 'Edit'; Match = $ariaLabel }
    $target = Find-StepOnce $p $step
    if (!$target) { $target = Wait-Step $p $step '設定密鑰欄位' }
    try { $target.SetFocus() } catch { }
    Start-Sleep -Milliseconds $pollMilliseconds
    if (!$ForceKeyboard) {
        try {
            $target.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($value)
            return 'ValuePattern'
        } catch { }
    }
    # 密碼欄位可能不提供 ValuePattern 或寫入無效：改以鍵盤全選覆寫（值僅含 ASCII 英數與減號）
    [System.Windows.Forms.SendKeys]::SendWait('^a')
    Start-Sleep -Milliseconds $pollMilliseconds
    [System.Windows.Forms.SendKeys]::SendWait($value)
    return 'SendKeys'
}
function Stop-SameExeInstances([string]$exePath) {
    # 只結束「同一個發行包」的殘留程序；不觸碰使用者其他版本的執行個體。
    $procs = Get-Process -Name 'Judicial3.Desktop' -ErrorAction SilentlyContinue
    foreach ($proc in @($procs)) {
        try {
            if ($proc.Path -eq $exePath) { $proc.Kill(); $proc.WaitForExit(5000) | Out-Null }
        } catch { }
    }
}
function Wait-NoProcess([string]$exePath, [string]$failureMessage) {
    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    while ([DateTime]::UtcNow -lt $deadline) {
        $left = @(Get-Process -Name 'Judicial3.Desktop' -ErrorAction SilentlyContinue | Where-Object { try { $_.Path -eq $exePath } catch { $false } })
        if ($left.Count -eq 0) { return }
        Start-Sleep -Milliseconds $pollMilliseconds
    }
    throw $failureMessage
}
function Start-Probe {
    $proc = Start-Process -FilePath $desktopExe -PassThru
    # 就緒＝本機 HTML 已由虛擬主機載入並渲染出可操作控制項
    $null = Wait-Step $proc @{ Type = 'Button'; Match = '建立案件' } 'WebView2 就緒檢查'
    return $proc
}
$script:startRetries = [System.Collections.Generic.List[string]]::new()
function Start-ProbeWithRetry {
    # 啟動本身若在就緒等待期間提前結束（非產品邏輯的啟動競態），記錄後重試一次；
    # 重試事實會寫進證據，不會靜默吞掉。
    try {
        return Start-Probe
    } catch {
        if ($_.Exception.Message -notlike '*程式提前結束*') { throw }
        $first = $_.Exception.Message
        Stop-SameExeInstances $desktopExe
        Wait-NoProcess $desktopExe '前一次啟動的程序未結束，無法重試。'
        $script:startRetries.Add($first)
        Write-Output "WARN: 啟動提前結束，已重試一次：$first"
        return Start-Probe
    }
}
function Stop-Probe($p) {
    if (!$p) { return }
    try {
        if (!$p.HasExited) {
            $p.CloseMainWindow() | Out-Null
            if (!$p.WaitForExit(10000)) { $p.Kill(); $p.WaitForExit(10000) | Out-Null }
        }
    } catch { }
    Wait-NoProcess $desktopExe '桌面程序未在時限內結束，單一實例鎖可能仍被佔用'
}
function Get-ListenerLines([int]$processId) {
    $all = (& netstat -ano | Out-String)
    return @($all -split "`r?`n" | Where-Object { $_ -match ("\s" + $processId + "\s*$") })
}

# ---- 1. 發行包 ------------------------------------------------------------
if ($DesktopFolder) {
    if (!(Test-Path -LiteralPath $DesktopFolder -PathType Container)) { throw "找不到指定的發行資料夾：$DesktopFolder" }
    $desktop = (Resolve-Path -LiteralPath $DesktopFolder).Path
} else {
    $publishedHere = Join-Path $env:TEMP ('judicial3-zero-install-publish-' + [Guid]::NewGuid().ToString('N'))
    Write-Output "發行 self-contained 資料夾版：$publishedHere"
    & $Dotnet publish (Join-Path $root 'src/Judicial3.Desktop') -c Release -r win-x64 --self-contained true -o $publishedHere
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }
    $desktop = $publishedHere
}
$desktopExe = Join-Path $desktop 'Judicial3.Desktop.exe'

Test-Step 'ZI-01' '發行包為 self-contained 資料夾版（自帶 .NET 執行階段，無需系統安裝）' {
    foreach ($required in @('Judicial3.Desktop.exe', 'hostfxr.dll', 'hostpolicy.dll', 'coreclr.dll', 'System.Private.CoreLib.dll', 'ui/index.html')) {
        $path = Join-Path $desktop ($required -replace '/', '\')
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "發行包缺少 $required" }
    }
    $runtimeConfig = Join-Path $desktop 'Judicial3.Desktop.runtimeconfig.json'
    $config = Get-Content -LiteralPath $runtimeConfig -Raw | ConvertFrom-Json
    $frameworks = @($config.runtimeOptions.includedFrameworks | ForEach-Object { "$($_.name) $($_.version)" })
    if ($frameworks.Count -eq 0) { throw 'runtimeconfig 沒有 includedFrameworks，非 self-contained。' }
    return "includedFrameworks：$($frameworks -join '、')"
}

Test-Step 'ZI-02' '發行包 SHA-256 清單（不含 .pdb）與檔案統計' {
    $manifestPath = Join-Path $evidence 'release-sha256.txt'
    $lines = foreach ($file in Get-ChildItem -LiteralPath $desktop -Recurse -File) {
        if ($file.Extension -eq '.pdb') { continue }
        $relative = $file.FullName.Substring($desktop.Length + 1).Replace('\', '/')
        $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $relative"
    }
    $lines = @($lines | Sort-Object)
    [System.IO.File]::WriteAllText($manifestPath, ($lines -join "`r`n") + "`r`n", (New-Object System.Text.UTF8Encoding($false)))
    $total = 0L
    foreach ($file in Get-ChildItem -LiteralPath $desktop -Recurse -File) { $total += $file.Length }
    $manifestFacts['manifestFile'] = $manifestPath
    $manifestFacts['fileCount'] = $lines.Count
    $manifestFacts['totalBytes'] = $total
    $exeHash = (Get-FileHash -LiteralPath $desktopExe -Algorithm SHA256).Hash.ToLowerInvariant()
    $manifestFacts['desktopExe'] = $desktopExe
    $manifestFacts['desktopExeSha256'] = $exeHash
    return "$($lines.Count) 個檔案、$total bytes；Judicial3.Desktop.exe SHA-256 $($exeHash.Substring(0,16))…"
}

Test-Step 'ZI-03' 'WebView2 Runtime 為機器既有元件（Win11 內建；不得要求安裝）' {
    $registry = 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}'
    $runtimeVersion = $null
    if (Test-Path $registry) { $runtimeVersion = (Get-ItemProperty $registry).pv }
    $installRoot = 'C:\Program Files (x86)\Microsoft\EdgeWebView\Application'
    $external = $null
    if ($runtimeVersion) { $external = Join-Path $installRoot $runtimeVersion }
    $webView2Facts['registryVersion'] = $runtimeVersion
    $webView2Facts['installRootExists'] = (Test-Path -LiteralPath $installRoot -PathType Container)
    $webView2Facts['versionedFolder'] = $external
    $webView2Facts['versionedFolderExists'] = ($external -and (Test-Path -LiteralPath $external -PathType Container))
    if (!$runtimeVersion) { throw '找不到 WebView2 Runtime 註冊資訊。' }
    return "WebView2 Runtime 版本 $runtimeVersion；資料夾存在=$($webView2Facts['versionedFolderExists'])"
}

# ---- 2. 資料夾版直接執行、無入站監聽 --------------------------------------
$dataDirectory = Join-Path $env:TEMP ('judicial3-zero-install-data-' + [Guid]::NewGuid().ToString('N'))
[System.IO.Directory]::CreateDirectory($dataDirectory) | Out-Null
$env:JUDICIAL3_DEV_DATA_DIRECTORY = $dataDirectory
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = '--force-renderer-accessibility'
$env:DOTNET_ROOT = ''
$env:DOTNET_MULTILEVEL_LOOKUP = '0'

Test-Step 'ZI-04' '資料夾版可直接執行：本機 HTML 經 WebView2 虛擬主機載入並渲染' {
    Stop-SameExeInstances $desktopExe
    $script:probe = Start-ProbeWithRetry
    try {
        $caseButton = Wait-Named $script:probe '建立案件' '虛擬主機載入檢查'
        $header = Wait-Named $script:probe '系統正常運作' '虛擬主機載入檢查'
        $processId = $script:probe.Id
        $script:listenerLines = Get-ListenerLines $processId
        return "程式 $processId 由 $desktop 直接執行；畫面元素「$caseButton」、「$header」"
    } catch {
        Stop-Probe $script:probe
        throw
    }
}

Test-Step 'ZI-05' '執行期間主程序無入站 TCP 監聽（UDP 與子程序另列未驗證）' {
    if (!$script:probe) { throw '程式未在執行，無法取樣監聽埠。' }
    $listeners = @($script:listenerLines | Where-Object { $_ -match 'LISTENING' })
    Stop-Probe $script:probe
    $script:probe = $null
    if ($listeners.Count -gt 0) { throw "主程序有入站監聽：" + ($listeners -join ' | ') }
    return "主程序 TCP LISTENING 0 條；netstat 相符列 $($script:listenerLines.Count) 條已存證"
}

# ---- 3. DPAPI 本機往返 ----------------------------------------------------
$script:dpapi = $null
try { $script:dpapi = [System.Security.Cryptography.ProtectedData] } catch { $script:dpapi = $null }
if (!$script:dpapi) {
    $dpapiAssembly = Join-Path $desktop 'System.Security.Cryptography.ProtectedData.dll'
    if (Test-Path -LiteralPath $dpapiAssembly) {
        Add-Type -Path $dpapiAssembly
        $script:dpapi = [System.Security.Cryptography.ProtectedData]
    }
}

$seededKey = 'zero-install-seeded-key-' + ([Guid]::NewGuid().ToString('N').Substring(0, 8))
$typedKey = 'zero-install-typed-key-' + ([Guid]::NewGuid().ToString('N').Substring(0, 8))
$secretPath = Join-Path $dataDirectory 'secrets\ai-api-key.dpapi'

Test-Step 'ZI-06' 'DPAPI CurrentUser 本機基準往返（PowerShell；T8 公司機項目的本機對照）' {
    if (!$script:dpapi) { throw '本機 PowerShell 無法取得 System.Security.Cryptography.ProtectedData。' }
    $scope = [System.Security.Cryptography.DataProtectionScope]::CurrentUser
    $encrypted = $script:dpapi::Protect([System.Text.Encoding]::UTF8.GetBytes($seededKey), $null, $scope)
    $decrypted = [System.Text.Encoding]::UTF8.GetString($script:dpapi::Unprotect($encrypted, $null, $scope))
    if ($decrypted -ne $seededKey) { throw 'DPAPI 往返不一致。' }
    $dpapiFacts['baselineRoundtrip'] = $true
    $dpapiFacts['baselineCipherBytes'] = $encrypted.Length
    $dpapiFacts['scope'] = 'CurrentUser'
    return "Protect/Unprotect 往返一致（密文 $($encrypted.Length) bytes）"
}

Test-Step 'ZI-07' '發行包程式載入外部產生的 DPAPI 密文（程式讀回方向）' {
    if (!$script:dpapi) { throw 'DPAPI 不可用。' }
    [System.IO.Directory]::CreateDirectory((Split-Path -Parent $secretPath)) | Out-Null
    $scope = [System.Security.Cryptography.DataProtectionScope]::CurrentUser
    [System.IO.File]::WriteAllBytes($secretPath, $script:dpapi::Protect([System.Text.Encoding]::UTF8.GetBytes($seededKey), $null, $scope))
    $script:probe = Start-ProbeWithRetry
    try {
        # 系統設定頁籤位於案件工作台內，先建立虛構案件再切換頁籤。
        Invoke-Probe $script:probe @(
            @{ Type = 'Button'; Match = '建立案件'; Use = 'Invoke' },
            @{ Type = 'Button'; Match = '建立'; Exact = $true; Use = 'Invoke' },
            @{ Type = 'Button'; Match = '系統設定'; Use = 'Invoke' }
        ) '建立虛構案件並開啟系統設定'
        $status = Wait-Named $script:probe 'API Key：已設定' 'AI 設定狀態檢查'
        return "以 PowerShell 產生密文後，發行包程式顯示「$status」"
    } catch {
        Stop-Probe $script:probe
        $script:probe = $null
        throw
    }
}

Test-Step 'ZI-08' '發行包程式儲存密文（程式寫入方向）：PowerShell 可解回相同明文' {
    if (!$script:dpapi) { throw 'DPAPI 不可用。' }
    if (!$script:probe) { throw '程式未在執行，無法驗證儲存方向。' }
    $null = Wait-Named $script:probe 'AI 設定' 'AI 設定卡片'
    Invoke-Probe $script:probe @(@{ Type = 'Edit'; Match = 'AI 模型名稱'; Use = 'Set'; Value = 'zero-install-probe-model' }) 'AI 模型欄位'
    $matched = $null
    $modes = [System.Collections.Generic.List[string]]::new()
    for ($attempt = 1; $attempt -le 2 -and !$matched; $attempt++) {
        $mode = Set-SecretField $script:probe 'AI API Key' $typedKey -ForceKeyboard:($attempt -eq 2)
        $modes.Add($mode)
        Invoke-Probe $script:probe @(@{ Type = 'Button'; Match = '儲存 AI 設定與 Key'; Use = 'Invoke' }) '儲存 AI 設定'
        $null = Wait-Named $script:probe 'Key 已以 DPAPI 加密儲存' '儲存後狀態'
        $decrypted = $null
        $deadline = [DateTime]::UtcNow.AddSeconds(15)
        while ([DateTime]::UtcNow -lt $deadline) {
            if (Test-Path -LiteralPath $secretPath) {
                $scope = [System.Security.Cryptography.DataProtectionScope]::CurrentUser
                try { $decrypted = [System.Text.Encoding]::UTF8.GetString($script:dpapi::Unprotect([System.IO.File]::ReadAllBytes($secretPath), $null, $scope)) } catch { $decrypted = $null }
            }
            if ($decrypted -eq $typedKey) { break }
            Start-Sleep -Milliseconds $pollMilliseconds
        }
        if ($decrypted -eq $typedKey) { $matched = $mode }
        elseif ($attempt -lt 2) { Write-Output "WARN: 第 1 次輸入（$mode）未被解回，改以鍵盤全選覆寫重試。" }
    }
    $dpapiFacts['inputModes'] = @($modes)
    $dpapiFacts['typedKeyMatched'] = [bool]$matched
    $dpapiFacts['secretPath'] = $secretPath
    if (!$matched) { throw "發行包程式寫入的密文無法解回輸入值（輸入模式：$($modes -join '、')）。" }
    $cipher = [System.IO.File]::ReadAllBytes($secretPath)
    if (-not $cipher) { throw '密文檔為空。' }
    $plain = [System.Text.Encoding]::UTF8.GetString($cipher)
    if ($plain.Contains($typedKey)) { throw '密文檔含明文。' }
    $dpapiFacts['cipherBytes'] = $cipher.Length
    return "輸入模式 $matched；密文 $($cipher.Length) bytes 可解回輸入值且不含明文"
}

Test-Step 'ZI-09' '清除 API Key 後本機不留密文檔' {
    if (!$script:probe) { throw '程式未在執行，無法驗證清除。' }
    Invoke-Probe $script:probe @(@{ Type = 'Button'; Match = '清除 API Key'; Use = 'Invoke' }) '清除 API Key'
    $null = Wait-Named $script:probe 'API Key 已清除' '清除後狀態'
    Stop-Probe $script:probe
    $script:probe = $null
    if (Test-Path -LiteralPath $secretPath) { throw '清除後仍存在密文檔。' }
    return '狀態顯示未設定，密文檔已不存在'
}

Test-Step 'ZI-10' '關閉後無殘留程序（單一實例鎖已釋放）' {
    Wait-NoProcess $desktopExe '桌面程序未在時限內結束。'
    return '同一發行包的執行個體已全部結束'
}

# ---- 4. 資料夾版實際產出的資料庫 ------------------------------------------
$runtimeFacts = [ordered]@{}
$runtimeDatabase = Join-Path (Join-Path $evidence 'runtime') 'development.sqlite3'

Test-Step 'ZI-11' '資料夾版在臨時資料夾實際產出可用的 judicial3 資料庫（零安裝、未使用系統 .NET）' {
    $source = Join-Path $dataDirectory 'development.sqlite3'
    if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw "找不到資料庫：$source" }
    [System.IO.Directory]::CreateDirectory((Split-Path -Parent $runtimeDatabase)) | Out-Null
    Copy-Item -LiteralPath $source -Destination $runtimeDatabase -Force
    $bytes = [System.IO.File]::ReadAllBytes($runtimeDatabase)
    $magic = [System.Text.Encoding]::ASCII.GetString($bytes, 0, 15)
    if ($magic -ne 'SQLite format 3') { throw "不是 SQLite 檔：$magic" }
    $sha = (Get-FileHash -LiteralPath $runtimeDatabase -Algorithm SHA256).Hash.ToLowerInvariant()
    $runtimeFacts['sourcePath'] = $source
    $runtimeFacts['evidenceCopy'] = $runtimeDatabase
    $runtimeFacts['sha256'] = $sha
    $runtimeFacts['bytes'] = $bytes.Length
    $runtimeFacts['dotnetRootCleared'] = ([string]::IsNullOrEmpty($env:DOTNET_ROOT))
    return "資料庫 $($bytes.Length) bytes、SHA-256 $($sha.Substring(0,16))…（複本存於證據目錄）"
}

# ---- 5. 證據與未涵蓋項 ----------------------------------------------------
$notVerified.Add('公司機實機：未簽章 EXE 政策（AppLocker／SmartScreen／白名單）、Word 開檔、USB 或內部共用搬入、預定程式資料夾可寫')
$notVerified.Add('子程序與 UDP 監聽、冷啟動時間與記憶體等其餘 L0 檢查項')
$notVerified.Add('WebView2 在無 Runtime 機器的降級行為（本機有 Runtime）')
$notVerified.Add('WebView2 虛擬主機 URL 本身不經 UIA 讀取；本檢查以本機 HTML 元素確實渲染為證')

$passed = @($checks | Where-Object { $_.pass }).Count
$failed = @($checks | Where-Object { -not $_.pass })
$report = [ordered]@{
    generatedUtc = [DateTimeOffset]::UtcNow.ToString('O')
    ticket = '07-backup-restore-zero-install'
    requirement = 'R-27 DPAPI 本機往返（本機範圍）；PLAN_v8.1 §7 零安裝驗收'
    note = '本清單在公司機部署約束下驗證發行包可攜性；不構成公司機實機驗收或業務核准。'
    desktopFolder = $desktop
    publishedByThisRun = $publishedHere
    desktopExe = $desktopExe
    manifest = $manifestFacts
    webView2 = $webView2Facts
    listeners = [ordered]@{ netstatMatchingLines = $listenerLines; tcpListeningCount = @($listenerLines | Where-Object { $_ -match 'LISTENING' }).Count }
    dpapi = $dpapiFacts
    runtime = $runtimeFacts
    dataDirectory = $dataDirectory
    startRetries = $script:startRetries
    checks = $checks
    notVerified = $notVerified
}
$reportPath = Join-Path $evidence 'zero-install-evidence.json'
[System.IO.File]::WriteAllText($reportPath, ($report | ConvertTo-Json -Depth 8), (New-Object System.Text.UTF8Encoding($false)))
Write-Output ""
Write-Output "檢查項目：$($checks.Count) 項，通過 $passed 項，未通過 $($failed.Count) 項。"
foreach ($item in $failed) { Write-Output ("  FAIL {0} {1}：{2}" -f $item.id, $item.description, $item.detail) }
Write-Output "證據：$reportPath"
Write-Output ("未涵蓋（不得視為通過）：`r`n - " + ($notVerified -join "`r`n - "))

# ---- 6. 清理（不刪除證據；只移除本腳本建立的暫存發行包與環境變數）--------
try { if ($script:probe) { Stop-Probe $script:probe } } catch { Write-Output "WARN: 清理程序失敗：$($_.Exception.Message)" }
Stop-SameExeInstances $desktopExe
Remove-Item Env:JUDICIAL3_DEV_DATA_DIRECTORY -ErrorAction SilentlyContinue
Remove-Item Env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS -ErrorAction SilentlyContinue
Remove-Item Env:DOTNET_ROOT -ErrorAction SilentlyContinue
Remove-Item Env:DOTNET_MULTILEVEL_LOOKUP -ErrorAction SilentlyContinue
if ($publishedHere -and !$KeepPublishedFolder -and (Test-Path -LiteralPath $publishedHere)) {
    Remove-Item -LiteralPath $publishedHere -Recurse -Force -ErrorAction SilentlyContinue
}
if ($failed.Count -gt 0) { exit 1 }
exit 0
