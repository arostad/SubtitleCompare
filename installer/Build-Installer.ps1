<#
    Builds the per-user Subtitle Compare installer with Inno Setup 6.

    Usage:
      .\installer\Build-Installer.ps1 -ExePath .\publish\SubtitleCompare.exe
      .\installer\Build-Installer.ps1 -ExePath .\publish\SubtitleCompare.exe -OutputDirectory .\dist

    Output: SubtitleCompare-Installer-v<version>.exe (no architecture in the name).
    -SignToolCommand (releasing CI job only) is an Inno sign tool command using
    $f for the file and $q for a quote; Inno then signs Setup and unins000.exe.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string]$ExePath,
    [string]$OutputDirectory,
    [string]$IsccPath,
    [string]$SignToolCommand
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Definition

$resolvedExe = (Resolve-Path -LiteralPath $ExePath).Path
$info = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($resolvedExe)
$version = (($info.ProductVersion) -split '\+')[0].Trim()
if ($version -notmatch '^\d+(?:\.\d+){2,3}$') {
    throw "The executable reports an unsupported product version: '$($info.ProductVersion)'."
}

if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path (Split-Path -Parent $root) 'dist'
}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$resolvedOutput = (Resolve-Path -LiteralPath $OutputDirectory).Path

if ([string]::IsNullOrWhiteSpace($IsccPath)) {
    $command = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue
    if ($command) {
        $IsccPath = $command.Source
    } else {
        $IsccPath = @(
            (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
            (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
            (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
        ) | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
    }
}
if ([string]::IsNullOrWhiteSpace($IsccPath) -or -not (Test-Path -LiteralPath $IsccPath)) {
    throw 'ISCC.exe was not found. Install Inno Setup 6 or pass -IsccPath.'
}

$isccArgs = @(
    "/DAppVersion=$version",
    "/DExePath=$resolvedExe",
    "/DOutputDir=$resolvedOutput"
)
if (-not [string]::IsNullOrWhiteSpace($SignToolCommand)) {
    Write-Host 'Signing Setup and the uninstaller during compile.'
    $isccArgs += '/DSign'
    $isccArgs += "/Ssigntool=$SignToolCommand"
}

Write-Host "Packaging Subtitle Compare $version with $IsccPath"
& $IsccPath @isccArgs (Join-Path $root 'SubtitleCompare.iss')
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup failed with exit code $LASTEXITCODE."
}

$installer = Join-Path $resolvedOutput "SubtitleCompare-Installer-v$version.exe"
if (-not (Test-Path -LiteralPath $installer)) {
    throw "Inno Setup did not produce $installer."
}
Write-Host "Built $installer"
