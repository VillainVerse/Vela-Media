# Builds a shippable release: self-contained publish, ZIP, and (optionally) the Inno Setup installer.
# Usage: powershell -ExecutionPolicy Bypass -File tools\package.ps1 [-Runtime win-x64|win-arm64] [-Installer] [-Sign]
# Signing reads VELA_SIGN_PFX + VELA_SIGN_PFX_PASSWORD, or VELA_SIGN_THUMBPRINT (Windows certificate store);
# VELA_SIGN_TIMESTAMP overrides the timestamp server (default DigiCert). Unsigned when none are set.
param(
    [string]$Configuration = 'Release',
    [string]$Runtime = 'win-x64',
    [switch]$Installer,
    [switch]$Sign
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

if ($Runtime -notin @('win-x64', 'win-arm64')) { throw "Unsupported runtime '$Runtime'. Use win-x64 or win-arm64." }
$arch = $Runtime -replace '^win-', ''

$signPfx = $env:VELA_SIGN_PFX
$signPfxPassword = $env:VELA_SIGN_PFX_PASSWORD
$signThumbprint = $env:VELA_SIGN_THUMBPRINT
$signTimestamp = if ($env:VELA_SIGN_TIMESTAMP) { $env:VELA_SIGN_TIMESTAMP } else { 'http://timestamp.digicert.com' }
$signingConfigured = [bool](($signPfx -and $signPfxPassword) -or $signThumbprint)
if ($Sign -and -not $signingConfigured) {
    throw 'Signing was requested but no certificate is configured. Set VELA_SIGN_PFX and VELA_SIGN_PFX_PASSWORD, or VELA_SIGN_THUMBPRINT.'
}

function Get-SignTool {
    $onPath = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if ($onPath) { return $onPath.Source }

    $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    if (Test-Path $kits) {
        $found = Get-ChildItem $kits -Directory | Sort-Object Name -Descending |
            ForEach-Object { Join-Path $_.FullName 'x64\signtool.exe' } |
            Where-Object { Test-Path $_ } |
            Select-Object -First 1
        if ($found) { return $found }
    }
    throw 'signtool.exe was not found. Install the Windows SDK signing tools or add signtool.exe to PATH.'
}

function Sign-Artifact([string]$Path, [string]$SignTool) {
    $signArgs = @('sign', '/fd', 'SHA256', '/td', 'SHA256', '/tr', $signTimestamp)
    if ($signPfx) { $signArgs += @('/f', $signPfx, '/p', $signPfxPassword) }
    else { $signArgs += @('/sha1', $signThumbprint) }
    $signArgs += $Path

    & $SignTool @signArgs
    if ($LASTEXITCODE -ne 0) { throw "Signing $Path failed" }
    & $SignTool verify /pa /q $Path
    if ($LASTEXITCODE -ne 0) { throw "Signature verification failed for $Path" }
    Write-Host "Signed: $Path" -ForegroundColor Green
}

$signTool = $null
if ($signingConfigured) { $signTool = Get-SignTool }
else { Write-Host 'No signing certificate configured; the release will be unsigned.' -ForegroundColor Yellow }

$version = (Select-String -Path (Join-Path $root 'Directory.Build.props') -Pattern '<Version>([^<]+)</Version>').Matches[0].Groups[1].Value
if (-not $version) { throw 'Could not read <Version> from Directory.Build.props' }

$publishDir = Join-Path $root "artifacts\publish\$Runtime"
$stageDir = Join-Path $root "artifacts\stage\VELA-Media-$version-$Runtime"
$distDir = Join-Path $root 'dist'
$zipPath = Join-Path $distDir "VELA-Media-$version-$Runtime.zip"

Write-Host "Packaging VELA-Media $version ($Runtime)" -ForegroundColor Cyan

foreach ($dir in @($publishDir, $stageDir)) {
    if (Test-Path $dir) { Remove-Item $dir -Recurse -Force }
}

dotnet publish (Join-Path $root 'src\VelaMedia.App\VelaMedia.App.csproj') `
    -c $Configuration -r $Runtime --self-contained true `
    -p:DebugType=None -p:DebugSymbols=false `
    -o $publishDir
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }

if (-not (Test-Path (Join-Path $publishDir 'VELA-Media.exe'))) { throw 'VELA-Media.exe is missing from the publish output' }
if (-not (Test-Path (Join-Path $publishDir "libvlc\$Runtime\libvlc.dll"))) { throw "libvlc for $Runtime is missing from the publish output" }

if ($signTool) { Sign-Artifact (Join-Path $publishDir 'VELA-Media.exe') $signTool }

Copy-Item (Join-Path $root 'README.md') $publishDir
Copy-Item (Join-Path $root 'THIRD-PARTY-NOTICES.md') $publishDir

New-Item -ItemType Directory -Force (Split-Path $stageDir -Parent) | Out-Null
Copy-Item $publishDir $stageDir -Recurse

New-Item -ItemType Directory -Force $distDir | Out-Null
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Compress-Archive -Path $stageDir -DestinationPath $zipPath -CompressionLevel Optimal

$sizeMb = [math]::Round((Get-Item $zipPath).Length / 1MB)
Write-Host "ZIP: $zipPath ($sizeMb MB)" -ForegroundColor Green

if ($Installer) {
    $iscc = @(
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
        # winget installs Inno Setup per-user by default
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
    ) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
    if (-not $iscc) { throw 'Inno Setup 6 (ISCC.exe) was not found. Install it from https://jrsoftware.org/isdl.php and rerun with -Installer.' }

    & $iscc "/DAppVersion=$version" "/DSourceDir=$publishDir" "/DArch=$arch" (Join-Path $root 'tools\installer\VELA-Media.iss')
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup failed' }

    $setupPath = Join-Path $distDir "VELA-Media-$version-$Runtime-setup.exe"
    if ($signTool) { Sign-Artifact $setupPath $signTool }
    Write-Host "Installer: $setupPath" -ForegroundColor Green
}
