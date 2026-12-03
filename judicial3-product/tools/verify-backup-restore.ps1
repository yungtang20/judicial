param(
    [string]$Dotnet = 'dotnet',
    [Parameter(Mandatory = $true)][string]$EvidenceDirectory
)
# 票 07（R-14）備份還原 E2E 的驅動腳本：只負責呼叫 tools/Judicial3.RestoreCheck，
# 把證據留在指定目錄，並以工具的結束碼為結束碼（fail-closed，不覆寫既有證據目錄）。
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

if (Test-Path -LiteralPath $EvidenceDirectory) { throw "證據目錄已存在，拒絕覆寫：$EvidenceDirectory" }
$project = Join-Path $root 'tools/Judicial3.RestoreCheck/Judicial3.RestoreCheck.csproj'
if (!(Test-Path -LiteralPath $project -PathType Leaf)) { throw "找不到檢查工具專案：$project" }

$output = & $Dotnet run --project $project -c Release -- $EvidenceDirectory 2>&1
$code = $LASTEXITCODE
$output | ForEach-Object { Write-Output $_ }

if (Test-Path -LiteralPath $EvidenceDirectory) {
    $evidence = (Resolve-Path -LiteralPath $EvidenceDirectory).Path
    $log = Join-Path $evidence 'restore-check.log'
    [System.IO.File]::WriteAllText($log, (($output | Out-String) + "`r`nexitCode=$code`r`n"), (New-Object System.Text.UTF8Encoding($false)))
    Write-Output "證據目錄：$evidence"
    $report = Join-Path $evidence 'restore-evidence.json'
    if (!(Test-Path -LiteralPath $report)) {
        Write-Output 'FAIL: 檢查工具未產生 restore-evidence.json。'
        exit 1
    }
    $json = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    $failed = @($json.checks | Where-Object { -not $_.pass })
    Write-Output ("檢查項目：{0} 項，未通過 {1} 項。" -f @($json.checks).Count, $failed.Count)
    foreach ($item in $failed) { Write-Output ("  FAIL {0} {1}：{2}" -f $item.id, $item.description, $item.detail) }
}

if ($code -ne 0) { Write-Output "FAIL: Judicial3.RestoreCheck 以結束碼 $code 結束。" }
exit $code
