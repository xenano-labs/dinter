#requires -Version 7.3
[CmdletBinding()]
param(
    [string]$Output,
    [string]$ExampleDirectory = (Join-Path $PSScriptRoot '../Examples'),
    [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+-[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*$')]
    [string]$CandidateVersion,
    [switch]$Verify
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
[xml]$properties = Get-Content -Raw -LiteralPath (Join-Path $root 'Directory.Build.props')
$version = if ($CandidateVersion) { $CandidateVersion } else { $properties.Project.PropertyGroup.DinterVersion }
if (-not $Output) {
    $Output = if ($CandidateVersion) { Join-Path $root "artifacts/candidates/windows/$CandidateVersion" }
        else { Join-Path $root 'artifacts/release/windows' }
}
$destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
$stage = [IO.Directory]::CreateTempSubdirectory('dinter-win-')
$publish = Join-Path $stage.FullName 'publish'

try {
    Push-Location -LiteralPath $root
    try {
        $publishArgs = @('publish', 'Unified/Unified.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained',
            '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
            '-p:EnableCompressionInSingleFile=true', '-p:UseSharedCompilation=false', '-m:1', '-nr:false', '-o', $publish)
        if ($CandidateVersion) { $publishArgs += "-p:DinterVersion=$CandidateVersion" }
        dotnet @publishArgs
        if ($LASTEXITCODE -ne 0) { throw "Dinter publish failed ($LASTEXITCODE)." }
    } finally { Pop-Location }

    $application = Join-Path $publish 'Dinter.exe'
    $binaryVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo($application).ProductVersion.Split('+')[0]
    if ($binaryVersion -ne $version) { throw "Expected Dinter $version, assembled $binaryVersion." }
    if ($Verify) {
        $examples = (Resolve-Path -LiteralPath $ExampleDirectory).Path
        $reports = Join-Path $destination 'verification'
        $null = New-Item -ItemType Directory -Force -Path $reports
        $test = [Diagnostics.ProcessStartInfo]::new($application)
        $test.UseShellExecute = $false
        $test.CreateNoWindow = $true
        foreach ($arg in @('--verify', (Join-Path $root 'Examples/ladera/Ladera-Solar.dint'),
            (Join-Path $root 'Examples/authoring/guia.html'), $reports,
            '-', $examples)) {
            $test.ArgumentList.Add($arg)
        }
        $test.Environment['DOTNET_BUNDLE_EXTRACT_BASE_DIR'] = Join-Path $stage.FullName 'bundle'
        $process = [Diagnostics.Process]::Start($test)
        try {
            if (!$process.WaitForExit(120000)) {
                $process.Kill()
                throw 'Windows verification exceeded two minutes.'
            }
            if ($process.ExitCode -ne 0) { throw "Windows verification failed; see $reports." }
        } finally { $process.Dispose() }
    }

    $installerName = "Dinter-Windows-x64-Setup-$version.exe"
    $installer = Join-Path $stage.FullName $installerName
    $portableName = if ($CandidateVersion) { "Dinter-Windows-x64-$version-portable.zip" }
        else { 'Dinter-Windows-x64-portable.zip' }
    $portable = Join-Path $stage.FullName $portableName
    Copy-Item -LiteralPath $application -Destination $installer
    if ($Verify) {
        $check = [Diagnostics.ProcessStartInfo]::new($installer)
        $check.UseShellExecute = $false
        $check.CreateNoWindow = $true
        $check.ArgumentList.Add('--verify-installer-name')
        $check.Environment['DOTNET_BUNDLE_EXTRACT_BASE_DIR'] = Join-Path $stage.FullName 'bundle'
        $process = [Diagnostics.Process]::Start($check)
        try {
            if (!$process.WaitForExit(30000)) {
                $process.Kill()
                throw 'Installer name verification timed out.'
            }
            if ($process.ExitCode -ne 0) { throw "Dinter did not recognize $installerName as an installer." }
        } finally { $process.Dispose() }
    }
    Compress-Archive -LiteralPath $application -DestinationPath $portable
    $appHash = (Get-FileHash -LiteralPath $application -Algorithm SHA256).Hash
    $archive = [IO.Compression.ZipFile]::OpenRead($portable)
    try {
        $entry = $archive.GetEntry('Dinter.exe')
        if ($archive.Entries.Count -ne 1 -or $null -eq $entry) { throw 'Unexpected portable archive contents.' }
        $stream = $entry.Open()
        try { $archiveHash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) }
        finally { $stream.Dispose() }
        if ($appHash -ne $archiveHash) { throw 'Portable application hash differs from the verified executable.' }
    } finally { $archive.Dispose() }

    $null = New-Item -ItemType Directory -Force -Path $destination
    foreach ($asset in @($installer, $portable)) { Copy-Item -LiteralPath $asset -Destination $destination -Force }
    $sums = foreach ($asset in @($installer, $portable)) {
        $hash = (Get-FileHash -LiteralPath $asset -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $([IO.Path]::GetFileName($asset))"
    }
    $sums | Set-Content -LiteralPath (Join-Path $destination 'SHA256SUMS.windows.txt') -Encoding utf8
    Get-Item -LiteralPath (Join-Path $destination $installerName), (Join-Path $destination $portableName)
} finally {
    $checked = (Resolve-Path -LiteralPath $stage.FullName).Path
    $temporaryRoot = [IO.Path]::TrimEndingDirectorySeparator((Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path)
    if ([IO.Path]::GetDirectoryName($checked) -eq $temporaryRoot -and
        [IO.Path]::GetFileName($checked).StartsWith('dinter-win-', [StringComparison]::Ordinal)) {
        Remove-Item -LiteralPath $checked -Recurse -Force
    }
}
