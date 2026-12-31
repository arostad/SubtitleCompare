<#
    Installer smoke test, run by CI on every build (and usable locally).

    1. Optionally checks Authenticode on the exe, the Portable and the installer
       (Valid, signer CN=Andrew Rostad, timestamped) and that Portable == exe.
    2. Fakes an old Install-SubtitleCompare.ps1 install (exe + shortcuts in
       %LOCALAPPDATA%\SubtitleCompare) with a settings file, then silent-installs
       and checks the takeover: old exe and shortcuts gone, settings kept, new
       shortcuts, Apps & Features entry, installed exe == exe, unins000.exe present
       (and signed when -RequireSignature).
    3. Silent uninstall keeps data; a second install + /REMOVEDATA=1 removes it.

    Uses the current user's profile. Do not run where a real install must survive.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string]$Installer,
    [Parameter(Mandatory)] [string]$Exe,
    [string]$Portable,
    [switch]$RequireSignature,
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\SubtitleCompare')
)

$ErrorActionPreference = 'Stop'
$errors = [System.Collections.Generic.List[string]]::new()
$appId = '{A1D0CD24-BD45-4F25-8858-6575BF341F11}_is1'
$uninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$appId"
$dataDir = Join-Path $env:LOCALAPPDATA 'SubtitleCompare'
$startLnk = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Subtitle Compare.lnk'
$deskLnk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Subtitle Compare.lnk'
$exeHash = (Get-FileHash -LiteralPath $Exe -Algorithm SHA256).Hash

function Fail([string]$m) { Write-Host "::error::$m"; $errors.Add($m) }

function Test-Signed([string]$label, [string]$path) {
    if (-not (Test-Path -LiteralPath $path)) { Fail "$label is missing ($path)"; return }
    $sig = Get-AuthenticodeSignature -FilePath $path
    $subject = if ($sig.SignerCertificate) { $sig.SignerCertificate.Subject } else { '' }
    $stamp = if ($sig.TimeStamperCertificate) { $sig.TimeStamperCertificate.Subject } else { '' }
    Write-Host "$label status=$($sig.Status) signer=$subject timestamp=$stamp"
    if ($sig.Status -ne 'Valid') { Fail "$label signature status is $($sig.Status)" }
    if ($subject -notmatch 'CN=Andrew Rostad') { Fail "$label signer is '$subject', expected CN=Andrew Rostad" }
    if (-not $sig.TimeStamperCertificate) { Fail "$label has no timestamp" }
}

function Target([string]$lnk) {
    if (-not (Test-Path -LiteralPath $lnk)) { return $null }
    (New-Object -ComObject WScript.Shell).CreateShortcut($lnk).TargetPath
}

function Install() {
    $p = Start-Process -FilePath $Installer -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/DIR=`"$InstallDir`"", '/LOG' -PassThru -Wait
    if ($p.ExitCode -ne 0) { Fail "Silent install exited $($p.ExitCode)" }
}

function Uninstall([string[]]$extra) {
    $unins = Join-Path $InstallDir 'unins000.exe'
    if (-not (Test-Path -LiteralPath $unins)) { Fail 'unins000.exe is missing; cannot uninstall'; return }
    $argList = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') + $extra
    $p = Start-Process -FilePath $unins -ArgumentList $argList -PassThru -Wait
    if ($p.ExitCode -ne 0) { Fail "Silent uninstall exited $($p.ExitCode)" }
    # The uninstaller re-launches itself from %TEMP%; wait for it to finish.
    for ($i = 0; $i -lt 120 -and ((Test-Path -LiteralPath $unins) -or (Test-Path -LiteralPath $uninstallKey)); $i++) { Start-Sleep -Milliseconds 500 }
}

# 1. Signatures
if ($RequireSignature) {
    Test-Signed 'SubtitleCompare.exe' $Exe
    if ($Portable) { Test-Signed 'SubtitleCompare-Portable.exe' $Portable }
    Test-Signed (Split-Path -Leaf $Installer) $Installer
}
if ($Portable -and (Get-FileHash -LiteralPath $Portable -Algorithm SHA256).Hash -ne $exeHash) {
    Fail 'SubtitleCompare-Portable.exe is not the same bytes as SubtitleCompare.exe'
}

# 2. Old-style install, then takeover
New-Item -ItemType Directory -Force $dataDir | Out-Null
Copy-Item -LiteralPath $Exe -Destination (Join-Path $dataDir 'SubtitleCompare.exe') -Force
Set-Content -LiteralPath (Join-Path $dataDir 'theme.txt') -Value 'dark' -NoNewline
$wsh = New-Object -ComObject WScript.Shell
foreach ($lnk in $startLnk, $deskLnk) {
    New-Item -ItemType Directory -Force (Split-Path $lnk) | Out-Null
    $s = $wsh.CreateShortcut($lnk); $s.TargetPath = Join-Path $dataDir 'SubtitleCompare.exe'; $s.Save()
}

Install
$installedExe = Join-Path $InstallDir 'SubtitleCompare.exe'
$unins = Join-Path $InstallDir 'unins000.exe'
if (-not (Test-Path -LiteralPath $installedExe)) { Fail 'Installed SubtitleCompare.exe is missing' }
elseif ((Get-FileHash -LiteralPath $installedExe -Algorithm SHA256).Hash -ne $exeHash) { Fail 'Installed SubtitleCompare.exe does not match SubtitleCompare.exe' }
if (-not (Test-Path -LiteralPath $unins)) { Fail 'unins000.exe is missing' }
if ($RequireSignature) {
    Test-Signed 'installed SubtitleCompare.exe' $installedExe
    Test-Signed 'installed unins000.exe' $unins
}
if (Test-Path -LiteralPath (Join-Path $dataDir 'SubtitleCompare.exe')) { Fail 'Old-style SubtitleCompare.exe was not removed' }
if ((Get-Content -LiteralPath (Join-Path $dataDir 'theme.txt') -Raw -ErrorAction SilentlyContinue) -ne 'dark') { Fail 'Settings were not kept during the takeover' }
foreach ($lnk in $startLnk, $deskLnk) {
    $t = Target $lnk
    if ($t -ne $installedExe) { Fail "$lnk points at '$t', expected $installedExe" }
}
$reg = Get-ItemProperty -LiteralPath $uninstallKey -ErrorAction SilentlyContinue
if (-not $reg) { Fail 'No Apps & Features entry' }
else {
    Write-Host "Apps & Features: $($reg.DisplayName) $($reg.DisplayVersion) by $($reg.Publisher)"
    if ($reg.DisplayName -ne 'Subtitle Compare') { Fail "DisplayName is '$($reg.DisplayName)'" }
    if ($reg.Publisher -ne 'Andy Rostad') { Fail "Publisher is '$($reg.Publisher)'" }
    $expected = ((Get-Item -LiteralPath $Exe).VersionInfo.ProductVersion -split '\+')[0]
    if ($reg.DisplayVersion -ne $expected) { Fail "DisplayVersion is '$($reg.DisplayVersion)', expected $expected" }
    if ($reg.UninstallString -notmatch '/SCPROMPT') { Fail 'UninstallString does not open the data prompt' }
    if ($reg.QuietUninstallString -match '/SCPROMPT') { Fail 'QuietUninstallString was changed' }
}

# 3. Silent uninstall keeps data
Uninstall @()
if (Test-Path -LiteralPath $installedExe) { Fail 'SubtitleCompare.exe is still installed after uninstall' }
if (Test-Path -LiteralPath $uninstallKey) { Fail 'Apps & Features entry is still there after uninstall' }
foreach ($lnk in $startLnk, $deskLnk) { if (Test-Path -LiteralPath $lnk) { Fail "$lnk is still there after uninstall" } }
if (-not (Test-Path -LiteralPath (Join-Path $dataDir 'theme.txt'))) { Fail 'A silent uninstall removed the settings' }

# /REMOVEDATA=1 removes data
Install
Uninstall @('/REMOVEDATA=1')
if (Test-Path -LiteralPath $dataDir) { Fail '/REMOVEDATA=1 did not remove %LOCALAPPDATA%\SubtitleCompare' }
if (Test-Path -LiteralPath $installedExe) { Fail 'SubtitleCompare.exe is still installed after the second uninstall' }

# 4. Update-check opt-out cases (fresh install -> true; opted-out -> stays false on upgrade; silent upgrade -> keeps true)
$updFile = Join-Path $dataDir 'check-updates-at-launch.txt'
if (Test-Path -LiteralPath $updFile) { Remove-Item -LiteralPath $updFile -Force }

# Case A: Fresh silent install enables update checks by default
Install
if (-not (Test-Path -LiteralPath $updFile)) { Fail 'Fresh silent install did not create check-updates-at-launch.txt' }
elseif ((Get-Content -Raw -LiteralPath $updFile).Trim() -ne 'true') { Fail "Fresh silent install wrote '$((Get-Content -Raw -LiteralPath $updFile).Trim())', expected 'true'" }

# Case B: Silent upgrade keeps enabled setting
Install
if ((Get-Content -Raw -LiteralPath $updFile).Trim() -ne 'true') { Fail 'Silent upgrade changed enabled update-check setting' }

# Case C: User who opted out stays opted out after silent upgrade
Set-Content -LiteralPath $updFile -Value 'false' -NoNewline
Install
if ((Get-Content -Raw -LiteralPath $updFile).Trim() -ne 'false') { Fail 'Silent upgrade overwrote user opt-out (expected false)' }

Uninstall @('/REMOVEDATA=1')

if ($errors.Count -gt 0) { throw "$($errors.Count) installer check(s) failed." }
Write-Host 'Installer checks passed.'
