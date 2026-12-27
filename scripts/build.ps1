# Run the same tests and Windows x64 packaging checks locally and in CI.
[CmdletBinding()]
param(
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'

function Invoke-MossSmokeTest([string]$Executable) {
    Write-Host "Testing $Executable"
    $process = Start-Process -FilePath $Executable -ArgumentList '--smoke-test' -PassThru `
        -WorkingDirectory (Split-Path -Parent $Executable) -WindowStyle Hidden
    try {
        if (-not $process.WaitForExit(60000)) {
            $process.Kill()
            $process.WaitForExit()
            throw "Smoke test timed out for $Executable"
        }
        if ($process.ExitCode -ne 0) {
            throw "Smoke test failed for $Executable (exit $($process.ExitCode))"
        }
    } finally {
        $process.Dispose()
    }
}

$root = Split-Path -Parent $PSScriptRoot
$artifacts = if ($OutputDirectory) {
    $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
} else {
    Join-Path $root 'artifacts'
}
$stage = Join-Path ([IO.Path]::GetTempPath()) ('Moss-build-' + [guid]::NewGuid().ToString('N'))
$previousExtractPath = $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR
Push-Location -LiteralPath $root
try {
    [xml]$props = Get-Content -LiteralPath 'Directory.Build.props' -Raw
    $version = $props.Project.PropertyGroup.Version.Trim()
    if ($version -notmatch '^[0-9]+\.[0-9]+\.[0-9]+$') { throw "Invalid Moss version '$version'" }
    $name = "Moss-$version-windows-x64"

    dotnet restore Moss.sln
    if ($LASTEXITCODE -ne 0) { throw 'Restore failed' }
    dotnet build Moss.sln -c $Configuration --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    dotnet run --project tests/Moss.Tests -c $Configuration --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }

    # Stage runtime packs and both round-trip extractions off the project
    # drive. Only verified downloads belong in the output directory.
    New-Item -ItemType Directory -Path $artifacts -Force | Out-Null
    New-Item -ItemType Directory -Path $stage | Out-Null
    $portable = Join-Path $stage 'portable'
    $single = Join-Path $stage 'single'
    $zip = Join-Path $stage "$name.zip"
    $exe = Join-Path $stage "$name.exe"
    $sums = Join-Path $stage "$name.sha256"
    $publish = @('publish', 'src/Moss.Windows', '-c', $Configuration, '-r', 'win-x64',
        '--artifacts-path', (Join-Path $stage 'intermediate'),
        '--self-contained', 'true', '-p:DebugType=None', '-p:DebugSymbols=false')

    dotnet @publish -o $portable
    if ($LASTEXITCODE -ne 0) { throw 'Portable publish failed' }
    # The renderer embeds its own artwork. Keep the full Windows guide and
    # notices offline without shipping the repository's screenshot and GIF gallery.
    Copy-Item -LiteralPath 'windows/README.md' -Destination (Join-Path $portable 'README.md')
    Copy-Item -LiteralPath 'LICENSE', 'licenses' -Destination $portable -Recurse
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($portable, $zip)

    dotnet @publish -o $single -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true
    if ($LASTEXITCODE -ne 0) { throw 'Single-file publish failed' }
    Copy-Item -LiteralPath (Join-Path $single 'Moss.exe') -Destination $exe

    # Exercise the actual distribution files, including native extraction into an empty cache.
    $extracted = Join-Path $stage 'extracted'
    [IO.Compression.ZipFile]::ExtractToDirectory($zip, $extracted)
    if ((Get-FileHash -LiteralPath (Join-Path $extracted 'README.md')).Hash -ne
        (Get-FileHash -LiteralPath 'windows/README.md').Hash) { throw 'Invalid Windows guide in ZIP' }
    Invoke-MossSmokeTest (Join-Path $extracted 'Moss.exe')
    $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = Join-Path $stage 'bundle'
    Invoke-MossSmokeTest $exe

    $installer = @(& (Join-Path $PSScriptRoot 'installer.ps1') -StagePath $portable -Destination $stage)
    if ($installer.Count -ne 3) { throw 'Expected a setup program, update package and feed' }
    $downloads = @($zip, $exe) + @($installer | ForEach-Object { Join-Path $stage $_ })
    $lines = foreach ($file in $downloads) {
        (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash + '  ' + (Split-Path -Leaf $file)
    }
    $lines | Set-Content -LiteralPath $sums -Encoding ascii
    Copy-Item -LiteralPath ($downloads + $sums) -Destination $artifacts -Force
    Write-Host "Built and checked $name setup, update feed, portable ZIP and standalone EXE in $artifacts"
} finally {
    $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = $previousExtractPath
    Pop-Location
    if ((Test-Path -LiteralPath $stage) -and (Resolve-Path -LiteralPath $stage).Path -eq $stage) {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}
