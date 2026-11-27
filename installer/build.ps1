<#
.SYNOPSIS
    Builds the Azza's System Monitor installer (Inno Setup 6).

.DESCRIPTION
    1. Reads the version from <Version> in Directory.Build.props (the single source of truth,
       also stamped into the assembly).
    2. Publishes the app into installer/out/publish: framework-dependent, win-x64, flat layout
       (LibreHardwareMonitorLib 0.9.6 is a RID-split package, so the RID matters). The folder is
       emptied first, so no stale file from an earlier build ends up in the installer.
    3. Compiles installer/AzzaSystemMonitor.iss with ISCC into
       installer/out/AzzaSystemMonitor-Setup-<version>.exe.
    4. Packs that setup together with a README.txt (from installer/README-setup.txt, with
       @VERSION@ filled in) and patchnotes.txt (PATCHNOTES.txt from the repository root,
       which must start with the version being built) into
       installer/out/AzzaSystemMonitor-Setup-<version>.zip -- the file to hand to people.

    Needs the .NET 10 SDK and Inno Setup 6 (winget install JRSoftware.InnoSetup).

    ASCII-only on purpose (see deploy/README.md#note-on-encoding). Runs in pwsh and in
    Windows PowerShell 5.1.

.EXAMPLE
    pwsh -File installer/build.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$RepoRoot   = Split-Path -Parent $PSScriptRoot
$Project    = Join-Path $RepoRoot 'src\SystemBarIndicator.App'
$PropsFile  = Join-Path $RepoRoot 'Directory.Build.props'
$IssFile    = Join-Path $PSScriptRoot 'AzzaSystemMonitor.iss'
$ReadmeTpl  = Join-Path $PSScriptRoot 'README-setup.txt'
$PatchNotes = Join-Path $RepoRoot 'PATCHNOTES.txt'
$OutDir     = Join-Path $PSScriptRoot 'out'
# MSBuild's publish step breaks on an apostrophe in the output path (MSB3094: the path sits
# inside a quoted item transform), and the repository folder may have one ("Azza's System
# Monitor"). The intermediate folders then go to TEMP; the setup and the zip still land in
# installer/out.
$WorkDir = $OutDir
if ($OutDir.Contains("'")) {
    $WorkDir = Join-Path ([System.IO.Path]::GetTempPath()) 'AzzaSystemMonitor-build'
    if ($WorkDir.Contains("'")) { throw "Neither $OutDir nor $WorkDir is free of apostrophes; dotnet publish cannot write there." }
}
New-Item -ItemType Directory -Path $OutDir, $WorkDir -Force | Out-Null
$PublishDir = Join-Path $WorkDir 'publish'
$PackageDir = Join-Path $OutDir 'package'

function Find-Iscc {
    $onPath = Get-Command 'ISCC.exe' -CommandType Application -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($onPath) { return $onPath.Path }

    # winget installs per-user into LOCALAPPDATA; the classic installer uses Program Files.
    $candidates = @()
    if ($env:LOCALAPPDATA)        { $candidates += Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe' }
    if (${env:ProgramFiles(x86)}) { $candidates += Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe' }
    if ($env:ProgramFiles)        { $candidates += Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe' }

    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return $candidate }
    }
    return $null
}

# --- Prerequisites first, so a missing tool fails before a long publish ---
$Iscc = Find-Iscc
if (-not $Iscc) {
    throw ('ISCC.exe (Inno Setup 6) was not found on PATH or in the usual install folders. ' +
           'Install it with: winget install JRSoftware.InnoSetup')
}
if (-not (Get-Command 'dotnet' -CommandType Application -ErrorAction SilentlyContinue)) {
    throw 'dotnet was not found on PATH. Install the .NET 10 SDK.'
}
if (-not (Test-Path -LiteralPath $ReadmeTpl -PathType Leaf)) {
    throw "Read-me template $ReadmeTpl is missing."
}
if (-not (Test-Path -LiteralPath $PatchNotes -PathType Leaf)) {
    throw "$PatchNotes is missing."
}

# --- 1) Version ---
[xml]$props = Get-Content -LiteralPath $PropsFile -Raw
$versionNode = $props.SelectSingleNode('/Project/PropertyGroup/Version')
if (-not $versionNode -or [string]::IsNullOrWhiteSpace($versionNode.InnerText)) {
    throw "No <Version> found in $PropsFile"
}
$Version = $versionNode.InnerText.Trim()
# The .iss stamps it into VersionInfoVersion, which accepts numbers only (up to four parts).
if ($Version -notmatch '^\d+(\.\d+){1,3}$') {
    throw "Version '$Version' in $PropsFile is not numeric (e.g. 1.2.0); the installer cannot use it."
}
Write-Host "Azza's System Monitor $Version"

# --- 2) Publish ---
Write-Host "[1/3] Publishing -> $PublishDir"
if (Test-Path -LiteralPath $PublishDir) {
    Remove-Item -LiteralPath $PublishDir -Recurse -Force
}
& dotnet publish $Project -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=false -p:PublishReadyToRun=false -o $PublishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed (exit $LASTEXITCODE)" }
if (-not (Test-Path -LiteralPath (Join-Path $PublishDir 'AzzaSystemMonitor.exe') -PathType Leaf)) {
    throw "dotnet publish succeeded but $PublishDir contains no AzzaSystemMonitor.exe"
}

# --- 3) Compile the installer ---
# The Inno Setup program does the installing, but it is not what people run: it becomes the
# payload inside our own setup window (src/SystemBarIndicator.Setup), which starts it silently.
Write-Host "[2/3] Compiling $IssFile with $Iscc"
$InnerDir = Join-Path $WorkDir 'inner'
& $Iscc "/DAppVersion=$Version" "/DPublishDir=$PublishDir" "/O$InnerDir" "/FAzzaSystemMonitor-Installer" $IssFile
if ($LASTEXITCODE -ne 0) { throw "ISCC failed (exit $LASTEXITCODE)" }

$Inner = Join-Path $InnerDir 'AzzaSystemMonitor-Installer.exe'
if (-not (Test-Path -LiteralPath $Inner -PathType Leaf)) {
    throw "ISCC reported success but $Inner is missing"
}

# The setup window, as one file, with the installer embedded. Framework-dependent like the
# app itself: the .NET 10 Desktop Runtime it needs is the one the app needs anyway.
Write-Host "      Publishing the setup window around it"
$SetupProject = Join-Path $RepoRoot 'src\SystemBarIndicator.Setup'
$SetupPublish = Join-Path $WorkDir 'setup-publish'
if (Test-Path -LiteralPath $SetupPublish) {
    Remove-Item -LiteralPath $SetupPublish -Recurse -Force
}
& dotnet publish $SetupProject -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true -p:PublishReadyToRun=false -p:DebugType=none "-p:PayloadPath=$Inner" -o $SetupPublish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish of the setup window failed (exit $LASTEXITCODE)" }

$Setup = Join-Path $OutDir "AzzaSystemMonitor-Setup-$Version.exe"
Copy-Item -LiteralPath (Join-Path $SetupPublish 'AzzaSystemMonitor-Setup.exe') -Destination $Setup -Force
if (-not (Test-Path -LiteralPath $Setup -PathType Leaf)) {
    throw "The setup window was published but $Setup is missing"
}

# --- 4) Zip for distribution: the setup plus a plain-text read-me ---
$Zip = Join-Path $OutDir "AzzaSystemMonitor-Setup-$Version.zip"
Write-Host "[3/3] Packing -> $Zip"
if (Test-Path -LiteralPath $PackageDir) {
    Remove-Item -LiteralPath $PackageDir -Recurse -Force
}
New-Item -ItemType Directory -Path $PackageDir | Out-Null

$readme = [System.IO.File]::ReadAllText($ReadmeTpl)
# ASCII keeps the read-me legible in any viewer and code page; fail loudly rather than
# shipping '?' where a typographic quote or dash slipped into the template.
if ($readme -match '[^\x00-\x7F]') {
    throw "$ReadmeTpl contains non-ASCII characters; keep it ASCII."
}
$readme = $readme.Replace('@VERSION@', $Version) -replace "`r?`n", "`r`n"
[System.IO.File]::WriteAllText((Join-Path $PackageDir 'README.txt'), $readme,
    [System.Text.Encoding]::ASCII)
Copy-Item -LiteralPath $Setup -Destination $PackageDir

# patchnotes.txt: PATCHNOTES.txt from the repository root as it is (hand-written, newest
# version on top). Its first version heading must be the version being built, so a release
# cannot go out without its notes. ASCII, like the read-me.
$notes = [System.IO.File]::ReadAllText($PatchNotes)
if ($notes -match '[^\x00-\x7F]') {
    throw "$PatchNotes must stay ASCII-only."
}
if ($notes -notmatch '(?m)^Version (\S+)') {
    throw "$PatchNotes has no 'Version X.Y.Z' heading."
}
if ($Matches[1] -ne $Version) {
    throw "$PatchNotes starts with version $($Matches[1]), but this build is $Version. Add the notes for $Version on top."
}
[System.IO.File]::WriteAllText((Join-Path $PackageDir 'patchnotes.txt'), ($notes -replace "`r?`n", "`r`n"),
    [System.Text.Encoding]::ASCII)

if (Test-Path -LiteralPath $Zip) { Remove-Item -LiteralPath $Zip -Force }
# Flat archive (no folder inside): "Extract All" already creates one named after the zip.
Compress-Archive -Path (Join-Path $PackageDir '*') -DestinationPath $Zip

Write-Host ""
Write-Host "Installer: $Setup"
Write-Host "Zip:       $Zip"
