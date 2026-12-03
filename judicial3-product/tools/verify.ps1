param(
    [string]$Dotnet = 'dotnet',
    [Parameter(Mandatory = $true)][string]$EvidenceDirectory
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if (Test-Path -LiteralPath $EvidenceDirectory) { throw '證據目錄已存在，拒絕覆寫。' }
New-Item -ItemType Directory -Path $EvidenceDirectory -ErrorAction Stop | Out-Null
$evidence = (Resolve-Path -LiteralPath $EvidenceDirectory).Path
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$projects = @(
    @{ name = 'domain'; path = 'tests/Judicial3.Domain.Tests/Judicial3.Domain.Tests.csproj' },
    @{ name = 'storage'; path = 'tests/Judicial3.Storage.Tests/Judicial3.Storage.Tests.csproj' }
)
$executions = @()
$results = @{}
foreach ($project in $projects) {
    $trx = "$($project.name).trx"
    $projectPath = Join-Path $root $project.path
    & $Dotnet test $projectPath --nologo --logger "trx;LogFileName=$trx" --results-directory $evidence
    $code = $LASTEXITCODE
    $trxPath = Join-Path $evidence $trx
    $hash = $null
    if (Test-Path -LiteralPath $trxPath) {
        $hash = (Get-FileHash -LiteralPath $trxPath -Algorithm SHA256).Hash
        [xml]$xml = Get-Content -LiteralPath $trxPath -Raw
        foreach ($result in $xml.SelectNodes("//*[local-name()='UnitTestResult']")) {
            $results[$result.testName] = $result.outcome
        }
    }
    $executions += [ordered]@{ project = $project.path; exitCode = $code; resultFile = $trx; resultSha256 = $hash }
}
$mapping = @{
    'R-02' = @('ReopenKeepsOriginalAndSeparatesCases', 'StaleRevisionCannotAppendOrChangeExistingSource')
    'R-03' = @('AppendingPreservesOriginalAndStalesPreviouslyConfirmedAnalysis', 'ReopenKeepsOriginalAndSeparatesCases')
    'R-12' = @('AppendingSourceAtomicallyStalesOnlyTheSameCasesAnalysis', 'FailedSourceInsertRollsBackRevisionAndDoesNotStaleAnalysis')
    'R-15' = @('StaleRevisionCannotAppendOrChangeExistingSource')
}
# acceptance 只能由人工或公司驗收證據升級，本腳本沒有這類輸入，一律維持 NOT VERIFIED。
$requirements = for ($number = 1; $number -le 30; $number++) {
    $id = 'R-{0:D2}' -f $number
    $checks = @()
    if ($mapping.ContainsKey($id)) {
        foreach ($test in $mapping[$id]) {
            $matched = @($results.Keys | Where-Object { $_ -eq $test -or $_.EndsWith('.' + $test) -or $_.Contains('.' + $test + '(') })
            $observed = @($matched | ForEach-Object { $results[$_] })
            $outcome = if ($observed.Count -eq 0) { 'NOT VERIFIED' } elseif (@($observed | Where-Object { $_ -ne 'Passed' }).Count -eq 0) { 'Passed' } else { 'NOT VERIFIED' }
            $checks += [ordered]@{ test = $test; outcome = $outcome; observedCases = $observed.Count }
        }
    }
    $partial = @($checks | Where-Object { $_.observedCases -gt 0 }).Count -gt 0
    [ordered]@{ id = $id; acceptance = 'NOT VERIFIED'; coverage = if ($partial) { 'PARTIAL' } else { 'UNMAPPED' }; checks = $checks }
}
$report = [ordered]@{
    generatedUtc = [DateTimeOffset]::UtcNow.ToString('O')
    note = '測試僅證明各列子行為；不得由部分通過推論 v8 需求或人工驗收已通過。'
    executions = $executions
    requirements = @($requirements)
}
$reportPath = Join-Path $evidence 'traceability.json'
$stream = [System.IO.File]::Open($reportPath, [System.IO.FileMode]::CreateNew)
try {
    $writer = [System.IO.StreamWriter]::new($stream, [System.Text.UTF8Encoding]::new($false))
    try { $writer.Write(($report | ConvertTo-Json -Depth 8)) } finally { $writer.Dispose() }
} finally { $stream.Dispose() }
Write-Output "追溯報告：$reportPath"
$drifted = @($requirements | ForEach-Object { $_.checks } | Where-Object { $_.observedCases -eq 0 })
if ($drifted.Count -gt 0) {
    Write-Output "追溯映射未對應到本次測試結果：$(($drifted | ForEach-Object { $_.test }) -join '、')"
    exit 1
}
if (@($executions | Where-Object { $_.exitCode -ne 0 -or !$_.resultSha256 }).Count -gt 0) { exit 1 }
