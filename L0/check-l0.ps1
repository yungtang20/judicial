param(
    [Parameter(Mandatory = $true)][string]$ExePath,
    [Parameter(Mandatory = $true)][string]$ReportDirectory
)
$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path -LiteralPath $ExePath).Path
$reportDir = (Resolve-Path -LiteralPath $ReportDirectory).Path
$reportPath = Join-Path $reportDir ("l0-" + [guid]::NewGuid().ToString('N') + '.json')
$report = [ordered]@{
    createdUtc = [DateTime]::UtcNow.ToString('o')
    machine = $env:COMPUTERNAME
    os = [System.Environment]::OSVersion.VersionString
    executableSha256 = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
    launch = 'NOT VERIFIED'
    listeners = 'NOT VERIFIED'
    companyWord = 'NOT VERIFIED'
    companyGemini = 'NOT VERIFIED'
    companyPortability = 'NOT VERIFIED'
    note = '本報告只記錄本次實際檢查，不將此電腦推定為公司電腦；UI、重啟與 Word 須另行操作並留證。'
}
$process = $null
try {
    $process = Start-Process -FilePath $exe -PassThru
    Start-Sleep -Seconds 5
    $process.Refresh()
    if ($process.HasExited) { $report.launch = "FAIL: exited $($process.ExitCode)" }
    else {
        $report.launch = 'PROCESS RUNNING; UI NOT VERIFIED'
        try {
            $listeners = @(Get-NetTCPConnection -State Listen -ErrorAction Stop | Where-Object { $_.OwningProcess -eq $process.Id })
            $report.listeners = if ($listeners.Count -eq 0) { 'NO TCP LISTENERS OBSERVED FOR MAIN PROCESS' } else { 'FAIL: MAIN PROCESS HAS TCP LISTENERS' }
            $report.listenerPorts = @($listeners | ForEach-Object { $_.LocalPort })
            $report.listenerScope = 'main process only; child processes and UDP not checked'
        } catch { $report.listeners = 'NOT VERIFIED: Get-NetTCPConnection failed'; }
    }
} finally {
    if ($process -and -not $process.HasExited) { $process.CloseMainWindow() | Out-Null; if (-not $process.WaitForExit(10000)) { Stop-Process -Id $process.Id } }
    $stream = [System.IO.File]::Open($reportPath, [System.IO.FileMode]::CreateNew)
    try {
        $writer = [System.IO.StreamWriter]::new($stream, [System.Text.UTF8Encoding]::new($false))
        try { $writer.Write(($report | ConvertTo-Json -Depth 5)) } finally { $writer.Dispose() }
    } finally { $stream.Dispose() }
    Write-Output "報告：$reportPath"
}
