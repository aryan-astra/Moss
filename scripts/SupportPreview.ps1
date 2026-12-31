# Build the standalone Windows client and exercise only local Cloudflare bindings.
[CmdletBinding()]
param([switch]$Check, [switch]$BuildOnly)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$service = Join-Path $root 'cloudflare'
$artifacts = Join-Path $root 'artifacts\SupportQA'
$exe = Join-Path $artifacts 'Moss-Windows-local.exe'

if ($env:OS -ne 'Windows_NT') { throw 'Run this preview on Windows.' }
if (-not (Test-Path -LiteralPath (Join-Path $service 'node_modules\miniflare\package.json'))) {
    throw 'Install the local test runtime first with npm --prefix cloudflare ci --ignore-scripts'
}
$node = (Get-Command node.exe -CommandType Application | Select-Object -First 1).Source
$dotnet = (Get-Command dotnet.exe -CommandType Application | Select-Object -First 1).Source
Push-Location -LiteralPath $root
try {
    if ($Check) {
        & $dotnet build tests/Moss.Tests/Moss.Tests.csproj --artifacts-path "$artifacts\Integrated" -c Release -m:1 --nologo
        if ($LASTEXITCODE) { throw 'Windows test build failed.' }
        $checks = Join-Path $artifacts 'Integrated\bin\Moss.Tests\release\Moss.Tests.exe'
        & $checks --support-checks
        if ($LASTEXITCODE) { throw 'Windows support checks failed.' }
        $previous = $env:MOSS_CHECKS_EXE
        Push-Location -LiteralPath $service
        try {
            & $node --test 'test/*.test.mjs'
            if ($LASTEXITCODE) { throw 'Worker unit tests failed.' }
            $env:MOSS_CHECKS_EXE = $checks
            & $node test/runtime.mjs
            if ($LASTEXITCODE) { throw 'Local Worker integration checks failed.' }
        } finally {
            $env:MOSS_CHECKS_EXE = $previous
            Pop-Location
        }
    }

    $output = Join-Path $artifacts 'single'
    & $dotnet publish src/Moss.Windows/Moss.Windows.csproj -c Release -r win-x64 --self-contained true `
        --artifacts-path "$artifacts\obj-win" --nologo -o $output -p:DebugType=None -p:DebugSymbols=false `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
    if ($LASTEXITCODE) { throw 'Windows local build failed.' }
    Copy-Item -LiteralPath (Join-Path $output 'Moss.exe') -Destination $exe -Force
    & $node "$service\local.mjs" --preview --smoke-test
    if ($LASTEXITCODE) { throw 'Local preview smoke test failed.' }
    Write-Host "Preview ready at $exe"
    if (-not $BuildOnly) {
        & $node "$service\local.mjs" --preview
        if ($LASTEXITCODE) { throw 'Windows preview could not start.' }
    }
} finally {
    Pop-Location
}
