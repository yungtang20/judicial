param([Parameter(Mandatory = $true)][string]$PublishDirectory)
$ErrorActionPreference = 'Stop'
$dir = (Resolve-Path -LiteralPath $PublishDirectory).Path
$exe = Join-Path $dir 'Judicial3.L0.exe'
if (!(Test-Path -LiteralPath $exe)) { throw "找不到 $exe" }
$hashes = @()
Get-ChildItem -LiteralPath $dir -File | Sort-Object Name | ForEach-Object {
    $hashes += [pscustomobject]@{ file = $_.Name; bytes = $_.Length; sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
}
$manifestPath = Join-Path $dir 'l0-sha256.txt'
$lines = $hashes | ForEach-Object { "$($_.sha256)  $($_.file)" }
Set-Content -LiteralPath $manifestPath -Value $lines -Encoding ascii
$webviewRuntime = 'NOT FOUND'
$keys = @('HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients', 'HKCU:\SOFTWARE\Microsoft\EdgeUpdate\Clients')
foreach ($k in $keys) { Get-ChildItem $k -ErrorAction SilentlyContinue | ForEach-Object { $p = Get-ItemProperty $_.PSPath; if ($p.name -match 'WebView2') { $webviewRuntime = $p.pv } } }
$report = [ordered]@{
    createdUtc = [DateTime]::UtcNow.ToString('o')
    exeSignature = (Get-AuthenticodeSignature -LiteralPath $exe).Status.ToString()
    files = $hashes
    webview2Runtime = $webviewRuntime
    manifest = $manifestPath
    note = '此清單不含案件資料；公司端測試須在目標電腦重跑並留存此清單與報告。'
}
$reportPath = Join-Path $dir 'l0-publish-info.json'
$report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8NoBOM
Write-Output "發行資訊：$reportPath"
Write-Output "雜湊清單：$manifestPath"
