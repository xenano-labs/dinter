[CmdletBinding()]
param(
    [Parameter(Mandatory)][Alias('Reader')][string]$Application,
    [Parameter(Mandatory)][string]$Output,
    [Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9.-]{3,50}$')][string]$Identity,
    [Parameter(Mandatory)][string]$Publisher,
    [Parameter(Mandatory)][string]$PublisherDisplayName,
    [Parameter(Mandatory)][ValidatePattern('^\d{1,5}\.\d{1,5}\.\d{1,5}\.0$')][string]$PackageVersion,
    [string]$MakeAppx
)

$ErrorActionPreference = 'Stop'
if (@($PackageVersion.Split('.') | Where-Object { [int]$_ -gt 65535 }).Count -gt 0) {
    throw 'Each package version component must be at most 65535.'
}
if (!$MakeAppx) {
    $sdk = Join-Path (Get-Item Env:'ProgramFiles(x86)').Value 'Windows Kits/10/bin'
    if (Test-Path -LiteralPath $sdk -PathType Container) {
        $MakeAppx = Get-ChildItem -LiteralPath $sdk -Directory | Where-Object Name -Match '^\d+\.\d+\.\d+\.\d+$' |
            Sort-Object { [Version]$_.Name } -Descending | ForEach-Object { Join-Path $_.FullName 'x64/makeappx.exe' } |
            Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    }
}
if (!$MakeAppx) {
    $cache = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget/packages' }
    $buildTools = Join-Path $cache 'microsoft.windows.sdk.buildtools'
    if (Test-Path -LiteralPath $buildTools -PathType Container) {
        $MakeAppx = Get-ChildItem -LiteralPath $buildTools -Recurse -Filter 'makeappx.exe' -File |
            Where-Object { $_.Directory.Name -eq 'x64' } |
            Sort-Object { $_.VersionInfo.FileVersionRaw } -Descending |
            Select-Object -First 1 -ExpandProperty FullName
    }
}
if (!$MakeAppx) { throw 'MakeAppx.exe was not found. Install the Windows SDK or pass -MakeAppx.' }

$destination = [IO.Path]::GetFullPath($Output)
if ([IO.Path]::GetExtension($destination) -ne '.msix') { throw 'The output must end in .msix.' }
$null = New-Item -ItemType Directory -Force -Path ([IO.Path]::GetDirectoryName($destination))
$staging = [IO.Directory]::CreateTempSubdirectory('dinter-msix-')
try {
    Copy-Item -LiteralPath $Application -Destination (Join-Path $staging.FullName 'Dinter.exe')
    [xml]$manifest = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'AppxManifest.xml')
    $manifest.Package.Identity.SetAttribute('Name', $Identity)
    $manifest.Package.Identity.SetAttribute('Publisher', $Publisher)
    $manifest.Package.Identity.SetAttribute('Version', $PackageVersion)
    $manifest.Package.Properties.PublisherDisplayName = $PublisherDisplayName
    $manifest.Save((Join-Path $staging.FullName 'AppxManifest.xml'))

    Add-Type -AssemblyName System.Drawing
    $assets = New-Item -ItemType Directory -Path (Join-Path $staging.FullName 'Assets')
    $icon = [Drawing.Image]::FromFile((Resolve-Path (Join-Path $PSScriptRoot '../../Viewer/Assets/Dinter.png')).Path)
    try {
        foreach ($asset in @(@{Name='StoreLogo'; Size=50}, @{Name='Square150'; Size=150}, @{Name='Square44'; Size=44})) {
            $bitmap = [Drawing.Bitmap]::new($icon, $asset.Size, $asset.Size)
            try {
                $bitmap.Save((Join-Path $assets.FullName ($asset.Name + '.png')), [Drawing.Imaging.ImageFormat]::Png)
            } finally { $bitmap.Dispose() }
        }
    } finally { $icon.Dispose() }

    & $MakeAppx pack /d $staging.FullName /p $destination /o
    if ($LASTEXITCODE -ne 0) { throw "MakeAppx failed with exit code $LASTEXITCODE." }
    $package = [IO.Compression.ZipFile]::OpenRead($destination)
    try {
        $entry = $package.GetEntry('Dinter.exe')
        if ($null -eq $entry) { throw 'The packaged application is missing.' }
        $bytes = $entry.Open()
        try { $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)) }
        finally { $bytes.Dispose() }
        if ($hash -ne (Get-FileHash -LiteralPath $Application -Algorithm SHA256).Hash) {
            throw 'The packaged application differs from the verified executable.'
        }
        $entry = $package.GetEntry('AppxManifest.xml')
        if ($null -eq $entry) { throw 'The packaged manifest is missing.' }
        $reader = [IO.StreamReader]::new($entry.Open())
        try { [xml]$packed = $reader.ReadToEnd() }
        finally { $reader.Dispose() }
        $actual = $packed.Package.Identity
        if ($actual.Name -ne $Identity -or $actual.Publisher -ne $Publisher -or $actual.Version -ne $PackageVersion) {
            throw 'The packaged manifest does not match the requested identity and version.'
        }
    } finally { $package.Dispose() }
} finally {
    $stagingPath = (Resolve-Path -LiteralPath $staging.FullName).Path
    $temporaryRoot = [IO.Path]::TrimEndingDirectorySeparator((Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path)
    if ([IO.Path]::GetDirectoryName($stagingPath) -eq $temporaryRoot -and
        [IO.Path]::GetFileName($stagingPath).StartsWith('dinter-msix-', [StringComparison]::Ordinal)) {
        Remove-Item -LiteralPath $stagingPath -Recurse -Force
    }
}
