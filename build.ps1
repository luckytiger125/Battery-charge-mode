$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

Write-Host '[1/2] Building React frontend...' -ForegroundColor Cyan
Push-Location (Join-Path $root 'frontend')
try {
    npm run build
    if ($LASTEXITCODE -ne 0) { throw 'Frontend build failed.' }
} finally {
    Pop-Location
}

Write-Host '[2/2] Publishing .NET 10 desktop app...' -ForegroundColor Cyan
$outDir = Join-Path $root 'dist'
Push-Location (Join-Path $root 'desktop')
try {
    dotnet publish -c Release -r win-x64 --self-contained false -o $outDir
    if ($LASTEXITCODE -ne 0) { throw 'Desktop publish failed.' }
} finally {
    Pop-Location
}

Write-Host "Build complete! Executable: $(Join-Path $outDir 'BatteryChargeMode.exe')" -ForegroundColor Green
