#requires -Version 7.4
# CI transports the locally signed public APK. Trust the digest in the
# reviewed Git revision, never a checksum returned by the download host.
[CmdletBinding()]
param([string]$Destination, [switch]$VerifySigning)

$ErrorActionPreference = 'Stop'
$android = Split-Path $PSScriptRoot -Parent
if (!$Destination) { $Destination = Join-Path (Split-Path $android -Parent) 'artifacts' }
$folder = [IO.Directory]::CreateDirectory($Destination).FullName
$release = Get-Content -LiteralPath (Join-Path $android 'release.json') -Raw | ConvertFrom-Json
$gradle = (Get-Content -LiteralPath (Join-Path $android 'app/build.gradle') -Raw).Replace("`r", '')
if ($release.source -cnotmatch '^https://[a-z0-9]{8}\.getmoss\.pages\.dev/Moss-Android\.apk$' -or
    $release.sha256 -cnotmatch '^[a-f0-9]{64}$' -or $release.sizeBytes -le 0 -or $release.sizeBytes -gt 64MB -or
    $release.versionName -cnotmatch '^\d+\.\d+\.\d+$' -or $release.versionCode -le 0 -or
    !$gradle.Contains("versionCode = $($release.versionCode)`n") -or
    !$gradle.Contains("versionName = '$($release.versionName)'")) {
    throw 'Expected the pinned release for this Android version.'
}

$file = Join-Path $folder 'Moss-Android.apk'
$temporary = Join-Path $folder ("android-" + [guid]::NewGuid().ToString('N') + '.tmp')
try {
    Invoke-WebRequest -Uri $release.source -OutFile $temporary -MaximumRedirection 0 -MaximumRetryCount 2
    if ((Get-Item -LiteralPath $temporary).Length -ne $release.sizeBytes -or
        (Get-FileHash -LiteralPath $temporary -Algorithm SHA256).Hash -ne $release.sha256) {
        throw 'The signed Android download differs from the release pin.'
    }
    if ($VerifySigning) {
        $tools = Join-Path $env:ANDROID_HOME 'build-tools/36.1.0'
        $pin = (Get-Content -LiteralPath (Join-Path $android 'release-certificate.sha256') -Raw).Trim()
        $report = & java -jar (Join-Path $tools 'lib/apksigner.jar') verify --print-certs $temporary
        if ($LASTEXITCODE -or ($report -join "`n") -notmatch 'Signer #1 certificate SHA-256 digest: ([a-f0-9]{64})' -or
            $Matches[1].ToLowerInvariant() -cne $pin) {
            throw 'APK does not match the release signing certificate.'
        }
        $aapt = if ($IsWindows) { 'aapt.exe' } else { 'aapt' }
        $manifest = & (Join-Path $tools $aapt) dump badging $temporary
        $identity = "package: name='dev.aryanastra.moss' versionCode='$($release.versionCode)' versionName='$($release.versionName)'"
        if ($LASTEXITCODE -or !$manifest[0].StartsWith($identity) -or $manifest -match '^application-debuggable') {
            throw 'APK does not match the expected Moss release.'
        }
    }
    [IO.File]::Move($temporary, $file, $true)
    $release | Select-Object versionCode, versionName, sizeBytes, sha256 | ConvertTo-Json |
        Set-Content -LiteralPath (Join-Path $folder 'moss-android.json') -Encoding utf8
    Write-Host "Verified Moss Android $($release.versionName) ($($release.sizeBytes) bytes)"
} finally {
    if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary }
}
