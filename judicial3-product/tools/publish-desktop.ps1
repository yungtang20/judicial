# Independent desktop publish (ADR-0013): the main program builds and
# publishes with no legal-skills provider present or configured.
# The separated provider is discovered at runtime via JUDICIAL3_LEGAL_MCP_*
# environment variables only; nothing is embedded in the publish output.
param(
    [string]$Configuration = "Release",
    [string]$Output = "artifacts/desktop"
)

$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")

foreach ($name in @("JUDICIAL3_LEGAL_MCP_FILE", "JUDICIAL3_LEGAL_MCP_ARGS", "JUDICIAL3_LEGAL_MCP_WORKDIR")) {
    Remove-Item "Env:$name" -ErrorAction SilentlyContinue
}

dotnet publish "src/Judicial3.Desktop/Judicial3.Desktop.csproj" -c $Configuration -r win-x64 --self-contained true -o $Output
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

$exe = Join-Path $Output "Judicial3.Desktop.exe"
if (-not (Test-Path $exe)) { throw "publish output missing: $exe" }
if (Test-Path (Join-Path $Output "legal-skill")) { throw "unexpected embedded legal-skill directory in publish output" }

Write-Output "publish-ok exe=$exe size=$((Get-Item $exe).Length) embedded-legal-skill=absent"
