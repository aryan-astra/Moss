# Local preview only. This never installs or publishes Moss.
param([switch]$Watch, [switch]$NoBrowser, [switch]$Review)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$beforeWatch = $env:DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER
$address = if ($Review) { 'http://127.0.0.1:53218/' } else { 'http://127.0.0.1:53217/' }
Push-Location -LiteralPath $root
try {
    $roster = $null
    try {
        $roster = Invoke-RestMethod ($address + 'roster') -TimeoutSec 2
    } catch { }
    if ($roster.pets.id -contains 'moss') {
        Write-Host "Moss Design Lab is already running at $address"
        if (!$NoBrowser) { Start-Process $address }
        return
    }
    if (Test-Path -LiteralPath 'artifacts\Use-MossSdk.ps1') {
        . .\artifacts\Use-MossSdk.ps1
    }
    Set-Location -LiteralPath (Join-Path $PSScriptRoot 'design-lab')
    $argsForLab = @()
    if ($Review) { $argsForLab += '--review' }
    if (!$NoBrowser) { $argsForLab += '--open' }
    if ($Watch) {
        $env:DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER = '1'
        & dotnet watch --non-interactive run --configuration Debug --property:UseAppHost=false -- @argsForLab
    } else {
        $config = if ($Review) { 'Debug' } else { 'Release' }
        & dotnet run --configuration $config --property:UseAppHost=false -- @argsForLab
    }
    if ($LASTEXITCODE) { throw "The lab stopped with exit code $LASTEXITCODE" }
} finally {
    $env:DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER = $beforeWatch
    Pop-Location
}
