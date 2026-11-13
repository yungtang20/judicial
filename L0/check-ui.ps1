param([Parameter(Mandatory = $true)][string]$ExePath)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$exe = (Resolve-Path -LiteralPath $ExePath).Path
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = '--force-renderer-accessibility'
function Start-L0 {
    $p = Start-Process -FilePath $exe -PassThru
    Start-Sleep -Seconds 8
    $p.Refresh()
    if ($p.HasExited -or $p.MainWindowHandle -eq 0) { throw '程式未開啟視窗' }
    return $p
}
function Stop-L0($p) {
    if ($p -and !$p.HasExited) { $p.CloseMainWindow() | Out-Null; if (!$p.WaitForExit(10000)) { Stop-Process -Id $p.Id } }
}
function Click-And-Check($p, [string]$name, [string]$expected) {
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
    $condition = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, $name)
    $button = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
    if (!$button) { throw "找不到按鈕：$name" }
    $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    $observed = @()
    for ($attempt = 0; $attempt -lt 20 -and !$observed; $attempt++) {
        Start-Sleep -Milliseconds 500
        $texts = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
        $observed = @($texts | ForEach-Object { $_.Current.Name } | Where-Object { $_ -like "*$expected*" })
    }
    if (!$observed) { $names = @($texts | ForEach-Object { $_.Current.Name }) -join ' | '; throw "操作 $name 後找不到預期結果：$expected；可見內容：$names" }
    Write-Output "$name : $($observed[0])"
}
$p = $null
try {
    $p = Start-L0
    Click-And-Check $p '建立虛構案件' '已寫入虛構案件'
    Click-And-Check $p '讀取虛構案件' '已讀取：虛構測試案件'
    Click-And-Check $p '產生並讀取 Word' '已建立、驗證並讀取測試 Word'
    Click-And-Check $p '測試 DPAPI' 'DPAPI 往返成功'
    Stop-L0 $p
    $p = Start-L0
    Click-And-Check $p '讀取虛構案件' '已讀取：虛構測試案件'
} finally { Stop-L0 $p; Remove-Item Env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS -ErrorAction SilentlyContinue }
