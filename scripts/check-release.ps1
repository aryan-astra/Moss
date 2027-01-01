#requires -Version 7.4
# Validate an isolated directory of CI downloads. No package is executed here.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Directory, [switch]$DesktopOnly)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
[xml]$props = Get-Content -LiteralPath "$root/Directory.Build.props" -Raw
$version = $props.Project.PropertyGroup.Version.Trim()
if ($version -cnotmatch '^[0-9]+\.[0-9]+\.[0-9]+$') { throw 'Invalid desktop version' }
$win = "Moss-$version-windows-x64"
$pkg = "AryanAstra.Moss-$version-full.nupkg"
$mac = "Moss-$version-macos-universal"
$linux = "Moss-$version-linux-x64"
$catalog = [ordered]@{
    "$win.sha256" = @("$win-Setup.exe", "$win.exe", "$win.zip", $pkg, 'releases.win.json')
    "$mac.sha256" = @("$mac.zip")
    "$linux.sha256" = @("$linux.tar.gz", "$linux.deb")
}

$expected = @()
if (!$DesktopOnly) { $expected += @('Moss-Android.apk', 'moss-android.json') }
foreach ($key in $catalog.Keys) {
    $expected += $key
    $expected += $catalog[$key]
}

$files = @(Get-ChildItem -LiteralPath $Directory -Force)
if ($files.Count -ne $expected.Count) { throw "Expected $($expected.Count) release assets, got $($files.Count)" }
$hashes = @{}
foreach ($file in $files) {
    if ($file.PSIsContainer -or $file.LinkType -or $file.Length -lt 1 -or $file.Name -cnotin $expected) {
        throw "Unexpected, empty or linked asset $($file.Name)"
    }
    $hashes[$file.Name] = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
}

foreach ($key in $catalog.Keys) {
    $pending = $catalog[$key]
    foreach ($line in Get-Content -LiteralPath (Join-Path $Directory $key)) {
        if ($line -cnotmatch '^([0-9A-Fa-f]{64})  ([A-Za-z0-9.-]+)$') { throw "Invalid line in $key" }
        $name = $Matches[2]
        if ($name -cnotin $pending -or $Matches[1] -ne $hashes[$name]) { throw "Unexpected name or digest for $name" }
        $pending = @($pending | Where-Object { $_ -cne $name })
    }
    if ($pending.Count) { throw "Missing digests in $key" }
}

$feed = Get-Content -LiteralPath (Join-Path $Directory 'releases.win.json') -Raw | ConvertFrom-Json
$entry = $feed.Assets[0]
if ($feed.Assets.Count -ne 1 -or $entry.PackageId -cne 'AryanAstra.Moss' -or $entry.Type -cne 'Full' -or
    $entry.Version -cne $version -or $entry.FileName -cne $pkg -or $entry.SHA256 -ne $hashes[$pkg] -or
    $entry.Size -ne (Get-Item -LiteralPath (Join-Path $Directory $pkg)).Length) {
    throw 'Windows feed does not match the update package'
}

if ($DesktopOnly) {
    Write-Host "Verified $($files.Count) desktop assets. This build cannot be published."
    return
}

$pin = Get-Content -LiteralPath "$root/android/release.json" -Raw | ConvertFrom-Json
$gradle = (Get-Content -LiteralPath "$root/android/app/build.gradle" -Raw).Replace("`r", '')
if (!$gradle.Contains("versionCode = $($pin.versionCode)`n") -or
    !$gradle.Contains("versionName = '$($pin.versionName)'")) {
    throw 'Android release pin does not match the source version'
}
$android = Get-Content -LiteralPath (Join-Path $Directory 'moss-android.json') -Raw | ConvertFrom-Json
if ($android.versionName -cne $pin.versionName -or $android.versionCode -ne $pin.versionCode -or
    $android.sha256 -ne $pin.sha256 -or $pin.sha256 -ne $hashes['Moss-Android.apk'] -or
    $android.sizeBytes -ne $pin.sizeBytes -or $pin.sizeBytes -ne (Get-Item -LiteralPath (Join-Path $Directory 'Moss-Android.apk')).Length) {
    throw 'Android update metadata or APK differs from the release pin'
}
Write-Host "Verified $($files.Count) assets across Windows, Android, macOS and Linux."
