# Local preview only. This never installs or publishes Moss.
param([switch]$Watch, [switch]$NoBrowser)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$beforeWatch = $env:DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER
$address = 'http://127.0.0.1:53217/'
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
    if (!$NoBrowser) { $argsForLab += '--open' }
    if ($Watch) {
        $env:DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER = '1'
        & dotnet watch --non-interactive run --configuration Debug --property:UseAppHost=false -- @argsForLab
    } else {
        & dotnet run --configuration Release --property:UseAppHost=false -- @argsForLab
    }
    if ($LASTEXITCODE) { throw "The lab stopped with exit code $LASTEXITCODE" }
} finally {
    $env:DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER = $beforeWatch
    Pop-Location
}
