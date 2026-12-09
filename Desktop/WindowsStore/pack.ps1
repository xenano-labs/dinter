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
    $MakeAppx = Get-ChildItem -LiteralPath $sdk -Directory | Where-Object Name -Match '^\d+\.\d+\.\d+\.\d+$' |
        Sort-Object { [Version]$_.Name } -Descending | ForEach-Object { Join-Path $_.FullName 'x64/makeappx.exe' } |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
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
} finally {
    $stagingPath = (Resolve-Path -LiteralPath $staging.FullName).Path
    $temporaryRoot = [IO.Path]::TrimEndingDirectorySeparator((Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path)
    if ([IO.Path]::GetDirectoryName($stagingPath) -eq $temporaryRoot -and
        [IO.Path]::GetFileName($stagingPath).StartsWith('dinter-msix-', [StringComparison]::Ordinal)) {
        Remove-Item -LiteralPath $stagingPath -Recurse -Force
    }
}
