[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    [switch]$SkipInstaller
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$solution = Join-Path $root 'LabsyncMaster.sln'
$msbuild = 'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe'
$iscc = 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe'

if (-not (Test-Path -LiteralPath $msbuild)) {
    throw "MSBuild not found: $msbuild"
}

if (-not (Test-Path -LiteralPath $solution)) {
    throw "Master solution not found: $solution"
}

& $msbuild $solution /t:Build /p:Configuration=$Configuration /v:minimal
if ($LASTEXITCODE -ne 0) {
    throw "MSBuild failed (exit $LASTEXITCODE)."
}

$bin = Join-Path $root "LabsyncMaster\bin\$Configuration"
$zip = Join-Path $root "dist\LabsyncMaster-$Configuration.zip"
$files = @(
    (Join-Path $bin 'LabsyncMaster.exe'),
    (Join-Path $bin 'LabsyncMaster.exe.config'),
    (Join-Path $bin 'labsync-lan.dll'),
    (Join-Path $bin 'Newtonsoft.Json.dll'),
    (Join-Path $bin 'labsync-master.env')
)

foreach ($file in $files) {
    if (-not (Test-Path -LiteralPath $file)) {
        throw "Missing build output: $file"
    }
}

$dist = Split-Path -Parent $zip
if (-not (Test-Path -LiteralPath $dist)) {
    New-Item -ItemType Directory -Path $dist -Force | Out-Null
}

if (Test-Path -LiteralPath $zip) {
    Remove-Item -LiteralPath $zip -Force
}

Compress-Archive -Path $files -DestinationPath $zip
Write-Host "Master PC build: $zip"

if (-not $SkipInstaller) {
    if (-not (Test-Path -LiteralPath $iscc)) {
        Write-Warning "Inno Setup compiler not found: $iscc (installer skipped)."
    }
    else {
        $iss = Join-Path $root 'installer\LabsyncMasterSetup.iss'
        & $iscc $iss
        if ($LASTEXITCODE -ne 0) {
            throw "Inno Setup failed (exit $LASTEXITCODE)."
        }
        Write-Host "Master PC installer: $(Join-Path $root 'installer\Output')"
    }
}
