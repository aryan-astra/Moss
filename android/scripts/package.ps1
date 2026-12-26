#requires -Version 7.4
<#
  Sign a release on Windows without passing secrets to Gradle. Run only
  after building and testing the unsigned APK. The first release requires
  -InitializeKey. Never silently replace a missing signing identity.
#>
[CmdletBinding()]
param(
    [switch]$InitializeKey,
    [string]$UnsignedApk,
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'This signing helper uses Windows data protection.' }
$android = Split-Path $PSScriptRoot -Parent
if (!$UnsignedApk) { $UnsignedApk = Join-Path $android 'app/build/outputs/apk/release/app-release-unsigned.apk' }
$source = (Resolve-Path -LiteralPath $UnsignedApk).Path
if (!$OutputDirectory) { $OutputDirectory = Join-Path (Split-Path $android -Parent) 'artifacts' }
$out = [IO.Directory]::CreateDirectory($OutputDirectory).FullName
$sdk = Join-Path $env:ANDROID_HOME 'build-tools/36.1.0'
$java = Join-Path $env:JAVA_HOME 'bin/java.exe'
$keytool = Join-Path $env:JAVA_HOME 'bin/keytool.exe'
$signer = Join-Path $sdk 'lib/apksigner.jar'
$zipalign = Join-Path $sdk 'zipalign.exe'
$aapt = Join-Path $sdk 'aapt2.exe'
foreach ($file in $java, $keytool, $signer, $zipalign, $aapt) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing tool $file" }
}
$badging = & $aapt dump badging $source
if ($LASTEXITCODE -or $badging -match '^application-debuggable' -or
    $badging[0] -cnotmatch "^package: name='dev\.aryanastra\.moss' versionCode='([1-9][0-9]*)' versionName='(\d+\.\d+\.\d+)'") {
    throw 'Expected a non-debuggable Moss Android release with numeric version.'
}
$code = [int]$Matches[1]
$name = $Matches[2]

# Only keytool and apksigner inherit the password. Keep it out of command
# arguments, the parent environment, the project and the release artifacts.
function Invoke-MossSigner([string]$Command, [string[]]$Arguments, [securestring]$Secret) {
    $start = [Diagnostics.ProcessStartInfo]::new($Command)
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    foreach ($arg in $Arguments) { $start.ArgumentList.Add($arg) }
    $start.Environment['MOSS_STORE_PASSWORD'] = [Net.NetworkCredential]::new('', $Secret).Password
    try {
        $proc = [Diagnostics.Process]::Start($start)
        $proc.WaitForExit()
        if ($proc.ExitCode) { throw "Signing tool exited with code $($proc.ExitCode)" }
    } finally {
        [void]$start.Environment.Remove('MOSS_STORE_PASSWORD')
        if ($proc) { $proc.Dispose() }
    }
}

$private = Join-Path $env:LOCALAPPDATA 'MossRelease/Android'
$store = Join-Path $private 'moss.p12'
$protected = Join-Path $private 'moss.dpapi'
$pin = Join-Path $android 'release-certificate.sha256'
if ($InitializeKey) {
    if ((Test-Path -LiteralPath $pin) -or (Test-Path -LiteralPath $private)) {
        throw 'A signing identity already exists. Restore it if needed, then omit -InitializeKey.'
    }
    [void](New-Item -ItemType Directory -Path $private)
    $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    & icacls.exe $private /inheritance:r /grant:r "*${sid}:(OI)(CI)(F)" | Out-Null
    if ($LASTEXITCODE) { throw 'Cannot restrict access to the signing folder' }
    $secret = ConvertTo-SecureString ([Convert]::ToBase64String(
        [Security.Cryptography.RandomNumberGenerator]::GetBytes(48))) -AsPlainText -Force
    try {
        $secret | ConvertFrom-SecureString | Set-Content -LiteralPath $protected -Encoding ascii
        Invoke-MossSigner $keytool @('-genkeypair','-alias','moss','-keystore',$store,'-storetype','PKCS12',
            '-storepass:env','MOSS_STORE_PASSWORD','-keypass:env','MOSS_STORE_PASSWORD',
            '-keyalg','RSA','-keysize','3072','-sigalg','SHA256withRSA','-validity','10950',
            '-dname','CN=Moss, O=Aryan Astra') $secret
    } finally { $secret.Dispose() }
}
if (!(Test-Path -LiteralPath $store) -or !(Test-Path -LiteralPath $protected)) {
    throw 'Missing signing identity. Restore the protected MossRelease Android key before signing an update.'
}
$work = [IO.Directory]::CreateTempSubdirectory('Moss-Android-')
try {
    $aligned = Join-Path $work.FullName 'aligned.apk'
    $signed = Join-Path $work.FullName 'Moss-Android.apk'
    & $zipalign -P 16 4 $source $aligned
    if ($LASTEXITCODE) { throw 'Alignment failed' }
    $secret = (Get-Content -LiteralPath $protected -Raw).Trim() | ConvertTo-SecureString
    try {
        Invoke-MossSigner $java @('-jar',$signer,'sign','--ks',$store,'--ks-key-alias','moss',
            '--ks-pass','env:MOSS_STORE_PASSWORD','--key-pass','env:MOSS_STORE_PASSWORD',
            '--v4-signing-enabled','false','--out',$signed,$aligned) $secret
    } finally { $secret.Dispose() }
    & $zipalign -c -P 16 4 $signed
    if ($LASTEXITCODE) { throw 'Signed APK is misaligned' }
    $report = & $java -jar $signer verify --verbose --print-certs $signed
    if ($LASTEXITCODE -or ($report -join "`n") -notmatch 'Signer #1 certificate SHA-256 digest: ([a-f0-9]{64})') {
        throw 'APK signature verification failed'
    }
    $identity = $Matches[1].ToLowerInvariant()
    if (Test-Path -LiteralPath $pin) {
        if ((Get-Content -LiteralPath $pin -Raw).Trim() -cne $identity) { throw 'Unexpected signing certificate' }
    } else {
        Write-Host "Record this public certificate SHA-256 in android/release-certificate.sha256: $identity"
    }
    $size = (Get-Item -LiteralPath $signed).Length
    if ($size -gt 64MB) { throw 'The updater cannot accept this file size.' }
    $descriptor = [ordered]@{ versionCode=$code; versionName=$name; sizeBytes=$size
        sha256=(Get-FileHash -LiteralPath $signed -Algorithm SHA256).Hash.ToLowerInvariant() }
    Copy-Item -LiteralPath $signed -Destination (Join-Path $out 'Moss-Android.apk') -Force
    $descriptor | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $out 'moss-android.json') -Encoding utf8
    $descriptor | ConvertTo-Json
} finally {
    foreach ($file in $aligned, $signed) {
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
    }
    $work.Delete()
}
