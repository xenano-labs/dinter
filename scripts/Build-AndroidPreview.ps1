param(
    [Parameter(Mandatory)] [string] $SigningBackup,
    [Parameter(Mandatory)] [string] $AndroidSdkDirectory,
    [Parameter(Mandatory)] [string] $JavaSdkDirectory,
    [Parameter(Mandatory)] [string] $OutputDirectory,
    [ValidateRange(1, 2100000000)] [int] $BuildNumber
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$output = [IO.Path]::GetFullPath($OutputDirectory, (Get-Location).Path)
$sdk = (Resolve-Path -LiteralPath $AndroidSdkDirectory).Path
$jdk = (Resolve-Path -LiteralPath $JavaSdkDirectory).Path
$signer = Get-ChildItem -LiteralPath (Join-Path $sdk 'build-tools') -Filter 'apksigner.jar' -Recurse |
    Sort-Object FullName -Descending | Select-Object -First 1
if (-not $signer) { throw 'Android SDK build tools with apksigner are required.' }

$secure = Get-Content -LiteralPath $SigningBackup -Raw | ConvertTo-SecureString
$saved = ConvertFrom-SecureString -SecureString $secure -AsPlainText | ConvertFrom-Json
$key = Join-Path ([IO.Path]::GetTempPath()) ('dinter-preview-' + [Guid]::NewGuid().ToString('N') + '.p12')
$previousPassword = $env:DINTER_ANDROID_PREVIEW_STORE_PASSWORD
Push-Location (Join-Path $repo 'Android')
try {
    [IO.File]::WriteAllBytes($key, [Convert]::FromBase64String($saved.keystore))
    $env:DINTER_ANDROID_PREVIEW_STORE_PASSWORD = $saved.password
    $arguments = @(
        'publish', 'Dinter.Android.csproj', '-c', 'Release', '-p:DinterAndroidPreview=true',
        '-p:AndroidPackageFormats=apk', "-p:AndroidSdkDirectory=$sdk", "-p:JavaSdkDirectory=$jdk",
        "-p:AndroidSigningKeyStore=$key", '-p:AndroidSigningKeyAlias=dinter-preview',
        '-p:AndroidSigningStorePass=env:DINTER_ANDROID_PREVIEW_STORE_PASSWORD',
        '-p:AndroidSigningKeyPass=env:DINTER_ANDROID_PREVIEW_STORE_PASSWORD', '-o', $output
    )
    if ($PSBoundParameters.ContainsKey('BuildNumber')) { $arguments += "-p:DinterBuildNumber=$BuildNumber" }
    & dotnet @arguments
    if ($LASTEXITCODE -ne 0) { throw 'Android Preview build failed.' }

    $apk = Join-Path $output 'app.dinter.preview-Signed.apk'
    $verification = & (Join-Path $jdk 'bin/java.exe') -jar $signer.FullName verify --print-certs $apk
    if ($LASTEXITCODE -ne 0) { throw 'Android Preview APK signature verification failed.' }
    $certificates = @( $verification | Select-String 'certificate SHA-256 digest: ([0-9a-f]{64})' |
        ForEach-Object { $_.Matches[0].Groups[1].Value } | Sort-Object -Unique )
    $expected = (Get-Content -LiteralPath 'preview-cert.sha256' -Raw).Trim()
    if ($certificates.Count -ne 1 -or $certificates[0] -ne $expected) {
        throw 'The APK certificate does not match the Dinter Preview release certificate.'
    }
    [xml]$settings = Get-Content -Raw -LiteralPath (Join-Path $repo 'Directory.Build.props')
    $version = $settings.Project.PropertyGroup.DinterVersion
    $expectedBuild = $settings.Project.PropertyGroup.DinterBuildNumber
    if ($PSBoundParameters.ContainsKey('BuildNumber')) { $expectedBuild = $BuildNumber }
    $aapt = Join-Path $signer.Directory.Parent.FullName 'aapt.exe'
    $badging = & $aapt dump badging $apk
    if ($LASTEXITCODE -ne 0 -or !($badging -like "package: name='app.dinter.preview' versionCode='$expectedBuild' versionName='$version'*")) {
        throw 'The APK identity or version differs from the Dinter Preview configuration.'
    }
    $installer = Join-Path $output 'Dinter-Android-preview.apk'
    Copy-Item -LiteralPath $apk -Destination $installer -Force
    Write-Output $installer
} finally {
    Pop-Location
    $env:DINTER_ANDROID_PREVIEW_STORE_PASSWORD = $previousPassword
    Remove-Item -LiteralPath $key -ErrorAction SilentlyContinue
}
