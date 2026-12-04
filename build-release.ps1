<#
.SYNOPSIS
    Builds the LabSync Master PC app and publishes a GitHub release.

.DESCRIPTION
    Usage:
        powershell -ExecutionPolicy Bypass -File build-release.ps1 -Version 1.1.0

    Bumps version references, builds Release, builds the Inno Setup installer,
    packages the auto-update zip, generates release notes from git history,
    commits + tags + pushes, and creates a GitHub release with both artifacts.

    -DryRun  builds the artifacts and prints the release notes without
             touching git or GitHub.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string]$Version,

    [switch]$DryRun
)

$ErrorActionPreference = 'Continue'

function Write-Step([string]$text) {
    Write-Host ""
    Write-Host "=== $text ===" -ForegroundColor Cyan
}

function Confirm-Step([string]$message) {
    if ($DryRun) {
        Write-Host "[dry-run] would proceed: $message" -ForegroundColor DarkGray
        return $false
    }
    $answer = Read-Host "$message [y/N]"
    return ($answer -match '^(y|yes)$')
}

if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Version must be X.Y.Z (e.g. 1.1.0). Got: $Version"
}
$Version4 = "$Version.0"

$root         = $PSScriptRoot
$sln          = Join-Path $root 'LabsyncMaster.sln'
$assemblyInfo = Join-Path $root 'LabsyncMaster\Properties\AssemblyInfo.cs'
$appConfig    = Join-Path $root 'LabsyncMaster\App.config'
$envFile      = Join-Path $root 'LabsyncMaster\labsync-master.env'
$iss          = Join-Path $root 'installer\LabsyncMasterSetup.iss'
$releaseDir   = Join-Path $root 'LabsyncMaster\bin\Release'
$setupOut     = Join-Path $root "installer\Output\LabsyncMasterSetup-$Version.exe"
$zip          = Join-Path $releaseDir "LabsyncMaster-v$Version.zip"
$msbuild      = 'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe'
$iscc         = 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe'
$repo         = 'DevOkss/LabsyncMaster'
$tag          = "v$Version"
$notesPath    = Join-Path $env:TEMP "labsync-master-release-notes.md"

if (-not (Test-Path $msbuild)) { throw "MSBuild not found: $msbuild" }
if (-not (Test-Path $iscc))    { throw "Inno Setup compiler not found: $iscc" }

if (-not $DryRun) {
    if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
        throw "'gh' CLI not found. Install GitHub CLI."
    }
    gh auth status 2>$null | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "gh is not authenticated. Run 'gh auth login' first." }
}

Write-Step "Stopping running Master PC apps"
Get-Process LabsyncMaster -ErrorAction SilentlyContinue | Stop-Process -Force
Write-Host "done."

Write-Step "Bumping version to $Version"

function Update-TextFile([string]$path, [string]$pattern, [string]$replacement, [string]$label) {
    if (-not (Test-Path -LiteralPath $path)) { throw "File not found: $path" }
    $content = Get-Content -LiteralPath $path -Raw
    if ($content -notmatch $pattern) {
        Write-Warning "Pattern not found in $label - file left unchanged: $pattern"
        return
    }
    $updated = $content -replace $pattern, $replacement
    Set-Content -LiteralPath $path -Value $updated -NoNewline
    Write-Host "  bumped $label"
}

Update-TextFile $assemblyInfo 'AssemblyVersion\("[^"]*"\)'     ('AssemblyVersion("' + $Version4 + '")')     'AssemblyVersion'
Update-TextFile $assemblyInfo 'AssemblyFileVersion\("[^"]*"\)' ('AssemblyFileVersion("' + $Version4 + '")') 'AssemblyFileVersion'
Update-TextFile $appConfig    'key="MasterVersion"\s+value="[^"]*"' ('key="MasterVersion" value="' + $Version + '"') 'App.config MasterVersion'
Update-TextFile $envFile      'MasterVersion=[^\r\n]*'          ('MasterVersion=' + $Version)                'labsync-master.env MasterVersion'
Update-TextFile $iss          '#define AppVersion\s+"[^"]*"'    ('#define AppVersion "' + $Version + '"')      'LabsyncMasterSetup.iss AppVersion'

Write-Step "Building Release"
& $msbuild $sln /t:Build /p:Configuration=Release /v:minimal
if ($LASTEXITCODE -ne 0) {
    Write-Warning "Build failed. Version files were changed but not committed. Revert with:"
    Write-Warning "  git checkout -- `"$appConfig`" `"$assemblyInfo`" `"$envFile`" `"$iss`""
    throw "MSBuild failed (exit $LASTEXITCODE)."
}

Write-Step "Building installer"
& $iscc $iss
if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed (exit $LASTEXITCODE)." }
if (-not (Test-Path $setupOut)) { throw "Installer not produced: $setupOut" }

Write-Step "Packaging update zip"
$files = @(
    (Join-Path $releaseDir 'LabsyncMaster.exe'),
    (Join-Path $releaseDir 'labsync-lan.dll'),
    (Join-Path $releaseDir 'Newtonsoft.Json.dll'),
    (Join-Path $releaseDir 'LabsyncMaster.exe.config')
)
foreach ($f in $files) {
    if (-not (Test-Path $f)) { throw "Missing release file: $f" }
}
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path $files -DestinationPath $zip
if (-not (Test-Path $zip)) { throw "Zip not created: $zip" }

Write-Host ""
Write-Host "Artifacts:" -ForegroundColor Green
Write-Host "  Setup: $setupOut"
Write-Host "  Zip  : $zip"

Write-Step "Generating release notes"
$lastTag = (& git tag --list --sort=-version:refname | Select-Object -First 1)
if ($lastTag) {
    $log = (& git log "$lastTag..HEAD" --oneline --no-merges)
}
else {
    $log = (& git log --oneline --no-merges)
}
if (-not $log) { $log = @("No commits.") }
$notes = "## LabSync Master PC v$Version`r`n`r`n" + ($log -join "`r`n") + "`r`n"
Set-Content -Path $notesPath -Value $notes -Encoding UTF8
Write-Host "Release notes preview:" -ForegroundColor Green
Write-Host ""
$notes
Write-Host ""
Write-Host "Notes saved to $notesPath (edit it, then confirm below)."

if ($DryRun) {
    Write-Host ""
    Write-Host "DRY RUN complete - no git/GitHub changes were made." -ForegroundColor Yellow
    exit 0
}

if (& git tag -l $tag) { throw "Tag $tag already exists locally." }
& gh release view $tag --repo $repo 2>$null | Out-Null
if ($LASTEXITCODE -eq 0) { throw "Release $tag already exists on GitHub." }

Write-Step "Commit + push"
$status = @(& git status --porcelain)
if ($status) {
    Write-Host "Working tree changes:" -ForegroundColor Yellow
    $status | ForEach-Object { Write-Host "  $_" }
    if (-not (Confirm-Step "Commit these changes as 'Bump to $tag' and push to origin?")) {
        throw "Aborted by user."
    }
    & git add -A
    & git commit -m "Bump to $tag"
    if ($LASTEXITCODE -ne 0) { throw "git commit failed." }
    & git push
    if ($LASTEXITCODE -ne 0) { throw "git push failed." }
}
else {
    Write-Host "No working tree changes to commit; continuing."
}

Write-Step "Tag"
if (-not (Confirm-Step "Create tag $tag and push it?")) {
    throw "Aborted by user."
}
& git tag $tag
& git push origin $tag
if ($LASTEXITCODE -ne 0) { throw "git push of tag failed." }

Write-Step "Create GitHub release"
if (-not (Confirm-Step "Create GitHub release $tag with the zip + setup?")) {
    throw "Aborted by user."
}
& gh release create $tag $zip $setupOut --repo $repo --title $tag --notes-file $notesPath
if ($LASTEXITCODE -ne 0) { throw "gh release create failed." }

Write-Host ""
Write-Host "Release $tag published:" -ForegroundColor Green
Write-Host "  https://github.com/$repo/releases/tag/$tag"
