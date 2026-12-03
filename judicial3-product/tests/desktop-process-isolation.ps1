param(
    [Parameter(Mandatory = $true)][string]$DesktopExe,
    [Parameter(Mandatory = $true)][string]$HarnessDll
)
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $DesktopExe -PathType Leaf) -or !(Test-Path -LiteralPath $HarnessDll -PathType Leaf)) {
    throw '請指定已建置的桌面程式及 UI harness DLL。'
}
if ((Split-Path -Leaf $DesktopExe) -ne 'Judicial3.Desktop.exe') { throw '桌面程式名稱不符。' }
if (Get-Process -Name 'Judicial3.Desktop' -ErrorAction SilentlyContinue) {
    throw '已有桌面程序，為保護現有工作而不執行測試。'
}
$testDir = Join-Path $env:TEMP ('judicial3-process-test-' + [Guid]::NewGuid().ToString('N'))
[System.IO.Directory]::CreateDirectory($testDir) | Out-Null
$env:JUDICIAL3_DEV_DATA_DIRECTORY = $testDir
$sentinel = $null
try {
    $sentinel = Start-Process -FilePath $DesktopExe -PassThru
    $deadline = [DateTime]::UtcNow.AddSeconds(45)
    do {
        $sentinel.Refresh()
        if ($sentinel.HasExited) { throw '測試專用桌面程序提前結束。' }
        if ($sentinel.MainWindowHandle -ne [IntPtr]::Zero) { break }
        Start-Sleep -Milliseconds 200
    } while ([DateTime]::UtcNow -lt $deadline)
    if ($sentinel.MainWindowHandle -eq [IntPtr]::Zero) { throw '測試專用桌面程序未就緒。' }

    $check = Join-Path $PSScriptRoot '../tools/check-desktop.ps1'
    $output = & pwsh -NoProfile -File $check -ExePath $DesktopExe 2>&1
    $exitCode = $LASTEXITCODE
    $sentinel.Refresh()
    if ($exitCode -eq 0 -or $sentinel.HasExited -or !("$output".Contains('[ACTIVE_DESKTOP]'))) {
        throw "桌面檢查未因既有程序而拒絕，或終止了該程序：$output"
    }
    Write-Output "PASS check-desktop: 拒絕啟動；既有程序仍存活。"

    $output = & dotnet $HarnessDll $DesktopExe 2>&1
    $exitCode = $LASTEXITCODE
    $sentinel.Refresh()
    if ($exitCode -eq 0 -or $sentinel.HasExited -or !("$output".Contains('[ACTIVE_DESKTOP]'))) {
        throw "UI harness 未因既有程序而拒絕，或終止了該程序：$output"
    }
    Write-Output "PASS UI harness: 拒絕啟動；既有程序仍存活。"
    Write-Output "虛構測試資料保留於：$testDir"
} finally {
    if ($sentinel) {
        $sentinel.Refresh()
        if (!$sentinel.HasExited) {
            $sentinel.CloseMainWindow() | Out-Null
            if (!$sentinel.WaitForExit(10000)) { $sentinel.Kill(); $sentinel.WaitForExit(10000) | Out-Null }
        }
        $sentinel.Dispose()
    }
}
