param(
    [switch]$FrameworkDependent,
    [string]$Version = '2.1.0'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

Write-Host '[1/3] Building React frontend...' -ForegroundColor Cyan
Push-Location (Join-Path $root 'frontend')
try {
    npm run build
    if ($LASTEXITCODE -ne 0) { throw 'Frontend build failed.' }
} finally {
    Pop-Location
}

Write-Host '[2/3] Publishing .NET 10 desktop app...' -ForegroundColor Cyan
$outDir = Join-Path $root 'dist'
if (Test-Path $outDir) { Remove-Item -Recurse -Force $outDir }

$selfContained = if ($FrameworkDependent) { 'false' } else { 'true' }
Push-Location (Join-Path $root 'desktop')
try {
    dotnet publish -c Release -r win-x64 --self-contained $selfContained -p:PublishReadyToRun=true -o $outDir
    if ($LASTEXITCODE -ne 0) { throw 'Desktop publish failed.' }
} finally {
    Pop-Location
}

Write-Host '[3/3] Checking Inno Setup compiler (optional)...' -ForegroundColor Cyan
$iscc = Get-Command iscc -ErrorAction SilentlyContinue
if (-not $iscc) {
    $defaultIscc = 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe'
    if (Test-Path $defaultIscc) { $iscc = Get-Item $defaultIscc }
}

if ($iscc) {
    $iss = Join-Path $root 'installer\setup.iss'
    & $iscc.FullName "/DMyAppVersion=$Version" $iss
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup build failed.' }
    Write-Host "Installer built in: $(Join-Path $root 'release')" -ForegroundColor Green
} else {
    Write-Host 'Inno Setup (ISCC.exe) not found locally; skipped installer step (GitHub Actions will build it automatically).' -ForegroundColor Yellow
}

Write-Host "Build complete! Executable: $(Join-Path $outDir 'BatteryChargeMode.exe')" -ForegroundColor Green
