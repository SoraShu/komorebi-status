#requires -Version 7.0
# Runs on a clean Windows runner. It must never replace an existing installation.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "artifacts\release\$Version"
$msi = Join-Path $out "KomorebiStatus-$Version-win-x64.msi"
$zip = Join-Path $out "KomorebiStatus-$Version-win-x64-portable.zip"
$installDir = Join-Path $env:LOCALAPPDATA 'Komorebi Status'
$menu = Join-Path ([Environment]::GetFolderPath('Programs')) 'Komorebi Status'
$key = 'HKCU:\Software\SoraShu\KomorebiStatus'
if ((Test-Path -LiteralPath $installDir) -or (Test-Path -LiteralPath $menu) -or
    (Test-Path -LiteralPath $key) -or (Get-Process -Name KomorebiStatus -ErrorAction SilentlyContinue)) {
    throw 'This test needs a clean Windows account without Komorebi Status.'
}

function Invoke-InstallerCheck([string]$Action) {
    $log = Join-Path $root "artifacts\msi-$Action.log"
    $arguments = "/$Action ""$msi"" /qn /norestart /L*v ""$log"""
    $process = Start-Process -FilePath msiexec.exe -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode -ne 0) {
        Get-Content -LiteralPath $log | Select-String -Pattern 'Return value 3' -Context 12,1
        throw "msiexec /$Action returned $($process.ExitCode)"
    }
}

Invoke-InstallerCheck 'i'
try {
    $exe = Join-Path $installDir 'KomorebiStatus.exe'
    if ((Get-Item -LiteralPath $exe).VersionInfo.FileVersion -ne "$Version.0" -or
        (Get-ItemPropertyValue -LiteralPath $key -Name Version) -ne $Version) {
        throw 'Incorrect installed version'
    }
    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        foreach ($entry in $archive.Entries) {
            $stream = $entry.Open()
            try { $hash = (Get-FileHash -InputStream $stream).Hash } finally { $stream.Dispose() }
            if ((Get-FileHash -LiteralPath (Join-Path $installDir $entry.Name)).Hash -ne $hash) {
                throw "Installed file differs from ZIP: $($entry.Name)"
            }
        }
    } finally { $archive.Dispose() }

    $shell = New-Object -ComObject WScript.Shell
    $links = @{ 'Komorebi Status' = ''; 'Komorebi Status with whkd' = '--start --whkd' }
    foreach ($item in $links.GetEnumerator()) {
        $path = Join-Path $menu "$($item.Key).lnk"
        $shortcut = $shell.CreateShortcut($path)
        if (!(Test-Path -LiteralPath $path) -or $shortcut.TargetPath -ne $exe -or $shortcut.Arguments -ne $item.Value) {
            throw "Invalid shortcut: $($item.Key)"
        }
    }
    # With no other instance running, --exit exercises the installed entry point without opening the UI.
    $app = Start-Process -FilePath $exe -ArgumentList '--exit' -WindowStyle Hidden -PassThru
    if (!$app.WaitForExit(30000) -or $app.ExitCode -ne 0) { throw 'Installed application failed to start' }
    Write-Host 'MSI version, payload, Start menu shortcuts and application launch verified.'
} finally {
    Invoke-InstallerCheck 'x'
}
if ((Test-Path -LiteralPath $installDir) -or (Test-Path -LiteralPath $menu) -or
    (Get-ItemProperty -LiteralPath $key -Name Version -ErrorAction SilentlyContinue)) {
    throw 'Uninstall left application files, menu or version registration behind'
}
Write-Host 'MSI uninstall verified.'
