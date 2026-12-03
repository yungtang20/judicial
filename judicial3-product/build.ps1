[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '.')).Path
Push-Location $root
try {
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $dotnet = if ($env:DOTNET_CLI -and (Test-Path -LiteralPath $env:DOTNET_CLI)) { $env:DOTNET_CLI } else { 'dotnet' }
    $artifacts = Join-Path $root 'artifacts'
    $desktopOut = Join-Path $artifacts 'desktop'
    if (-not (Test-Path -LiteralPath $artifacts)) { New-Item -ItemType Directory -Path $artifacts -ErrorAction Stop | Out-Null }

    # 1. restore with lock file generation (Judicial3.Desktop declares RuntimeIdentifiers=win-x64,
    #    so its lock file carries the win-x64 RID graph together with the plain framework graph)
    & $dotnet restore
    if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed with exit code $LASTEXITCODE" }

    # 2. verify lock files, including the win-x64 RID graph, satisfy the central versions
    & $dotnet restore --locked-mode
    if ($LASTEXITCODE -ne 0) { throw "dotnet restore --locked-mode failed with exit code $LASTEXITCODE" }

    # 3. run all tests in the solution
    & $dotnet test Judicial3.sln --nologo
    if ($LASTEXITCODE -ne 0) { throw "dotnet test Judicial3.sln failed with exit code $LASTEXITCODE" }

    # 4. publish the desktop app (publish restores the same win-x64 RID graph locked and verified above)
    & $dotnet publish src/Judicial3.Desktop -c Release -r win-x64 --self-contained true -o $desktopOut
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

    # 5. recursive SHA256 manifest of the published desktop output
    $sums = Join-Path $desktopOut 'SHA256SUMS.txt'
    $lines = foreach ($file in Get-ChildItem -LiteralPath $desktopOut -Recurse -File) {
        if ($file.Extension -eq '.pdb') { continue }
        if ($file.FullName -eq $sums) { continue }
        $relative = $file.FullName.Substring($desktopOut.Length + 1).Replace('\', '/')
        $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $relative"
    }
    [System.IO.File]::WriteAllText($sums, ($lines -join "`r`n") + "`r`n", (New-Object System.Text.UTF8Encoding($false)))

    # 6. record vulnerable package audit
    $vulnerabilities = Join-Path $artifacts 'vulnerabilities.txt'
    & $dotnet list package --vulnerable
    if ($LASTEXITCODE -eq 0) {
        & $dotnet list package --vulnerable 2>&1 | Out-File -LiteralPath $vulnerabilities -Encoding utf8
    }

    # 7. SBOM: CycloneDX .NET tool. The tool package is CycloneDX; --tool-path installs a
    #    dotnet-CycloneDX.exe shim next to .store, and the command line is <path> -o <dir> -fn <file> -F Json.
    $tools = Join-Path $root '.tools'
    $cyclonedx = Join-Path $tools 'dotnet-CycloneDX.exe'
    if (-not (Test-Path -LiteralPath $cyclonedx)) {
        & $dotnet tool install CycloneDX --tool-path $tools 2>&1
        if ($LASTEXITCODE -ne 0) { throw "dotnet tool install CycloneDX failed with exit code $LASTEXITCODE" }
        if (-not (Test-Path -LiteralPath $cyclonedx)) { throw "CycloneDX tool install did not create $cyclonedx" }
    }

    $sbom = Join-Path $artifacts 'sbom.cdx.json'
    & $cyclonedx Judicial3.sln -o $artifacts -fn sbom.cdx.json -F Json 2>&1
    if ($LASTEXITCODE -ne 0) { throw "CycloneDX SBOM generation failed with exit code $LASTEXITCODE" }
    if (-not (Test-Path -LiteralPath $sbom)) { throw "CycloneDX SBOM generation did not create $sbom" }

    Write-Output 'build.ps1 completed.'
}
finally {
    Pop-Location
}
