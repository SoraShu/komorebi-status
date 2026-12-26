#requires -Version 7.0
[CmdletBinding()]
param([string]$Tag)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location -LiteralPath $root
try {
    $project = 'src\KomorebiStatus'
    $version = ([xml](Get-Content -Raw "$project\KomorebiStatus.csproj")).Project.PropertyGroup.Version
    if ($version -cnotmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$' -or
        [int]$Matches[1] -gt 255 -or [int]$Matches[2] -gt 255 -or [int]$Matches[3] -gt 65535) {
        throw "Expected an MSI-compatible major.minor.patch version, got $version"
    }
    if ($Tag -and $Tag -cne "v$version") { throw "Release tag '$Tag' must match v$version" }
    $identity = ([xml](Get-Content -Raw "$project\app.manifest")).assembly.assemblyIdentity
    if ($identity.version -ne "$version.0") { throw "Update app.manifest to $version.0" }

    $name = "KomorebiStatus-$version-win-x64"
    $payload = "artifacts\package\$version"
    $out = Join-Path $root "artifacts\release\$version"
    $null = New-Item -ItemType Directory -Path $out -Force
    & "$PSScriptRoot\publish.ps1" -SelfContained -OutputFolder $payload
    $exe = Get-Item -LiteralPath "$payload\KomorebiStatus.exe"
    if ($exe.VersionInfo.FileVersion -ne "$version.0") { throw 'Published executable version mismatch' }
    Copy-Item -LiteralPath LICENSE,docs\README.txt -Destination $payload -Force

    # Include licenses from the runtime packs that were actually bundled.
    $runtime = Get-Content -Raw "$project\bin\Release\net8.0-windows\win-x64\KomorebiStatus.runtimeconfig.json" |
        ConvertFrom-Json
    $assets = Get-Content -Raw "$project\obj\project.assets.json" | ConvertFrom-Json -AsHashtable
    $notices = foreach ($pack in $runtime.runtimeOptions.includedFrameworks) {
        $id = ($pack.name + '.Runtime.win-x64').ToLowerInvariant()
        $paths = foreach ($folder in $assets.packageFolders.Keys) {
            $dir = Join-Path $folder $id $pack.version
            if (Test-Path -LiteralPath $dir) { $dir }
        }
        $path = $paths | Select-Object -First 1
        if (!$path) { throw "Missing runtime pack $id" }
        $files = Get-ChildItem -LiteralPath $path -File |
            Where-Object { $_.Name -match '^(LICENSE|THIRD-PARTY-NOTICES)(\.txt)?$' } | Sort-Object Name
        if (!$files -or !($files.Name -match '^LICENSE')) { throw "Missing license for $id" }
        foreach ($file in $files) {
            "=== $($pack.name) $($pack.version) / $($file.Name) ==="
            Get-Content -Raw -LiteralPath $file.FullName
        }
    }
    if (!$notices) { throw 'The release must include the .NET runtime' }
    $notices | Set-Content -LiteralPath "$payload\THIRD-PARTY-NOTICES.txt" -Encoding utf8NoBOM

    # Use an explicit allowlist. Never include a stale PDB, config or other local file.
    $files = @('KomorebiStatus.exe','Start-with-whkd.cmd','README.txt','LICENSE','THIRD-PARTY-NOTICES.txt')
    $zip = Join-Path $out "$name-portable.zip"
    $dest = [IO.File]::Create($zip)
    $archive = [IO.Compression.ZipArchive]::new($dest, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in $files) {
            $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $archive, (Join-Path $root $payload $file), $file, [IO.Compression.CompressionLevel]::Fastest)
        }
    } finally { $archive.Dispose() }

    dotnet tool restore
    if ($LASTEXITCODE) { throw 'WiX restore failed' }
    $msi = Join-Path $out "$name.msi"
    dotnet tool run wix build installer\Package.wxs -arch x64 -d "Version=$version" -d "Payload=$payload" -pdbtype none -out $msi
    if ($LASTEXITCODE) { throw 'MSI build failed' }
    # ICE91 concerns per-machine installs. This MSI installs only for the current user.
    dotnet tool run wix msi validate -sice ICE91 $msi
    if ($LASTEXITCODE) { throw 'MSI validation failed' }

    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        if ($archive.Entries.Count -ne $files.Count) { throw 'Unexpected ZIP contents' }
        foreach ($file in $files) {
            $entry = $archive.GetEntry($file).Open()
            try { $hash = (Get-FileHash -InputStream $entry).Hash } finally { $entry.Dispose() }
            if ($hash -ne (Get-FileHash -LiteralPath "$payload\$file").Hash) { throw "ZIP mismatch for $file" }
        }
    } finally { $archive.Dispose() }

    $sums = foreach ($file in Get-Item -LiteralPath $zip,$msi) {
        "$((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($file.Name)"
    }
    [IO.File]::WriteAllText((Join-Path $out 'SHA256SUMS.txt'), ($sums -join "`n") + "`n")
    Write-Host "Verified Windows x64 packages in $out"
    $sums
} finally {
    Pop-Location
}
