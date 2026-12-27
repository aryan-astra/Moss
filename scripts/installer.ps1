# Package the tested, self-contained publish directory from build.ps1.
# Return only the three release asset names to the caller.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$StagePath,
    [Parameter(Mandatory)][string]$Destination
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$stage = (Resolve-Path -LiteralPath $StagePath).Path
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
[xml]$props = Get-Content -LiteralPath (Join-Path $root 'Directory.Build.props') -Raw
$version = $props.Project.PropertyGroup.Version.Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Invalid Moss version '$version'" }
$id = 'AryanAstra.Moss'
$setup = "Moss-$version-windows-x64-Setup.exe"
$package = "$id-$version-full.nupkg"
$feed = 'releases.win.json'
$assets = @($setup, $package, $feed)
foreach ($asset in $assets) {
    if (Test-Path -LiteralPath (Join-Path $output $asset)) { throw "Asset already exists: $asset" }
}

$app = Get-Item -LiteralPath (Join-Path $stage 'Moss.exe')
if ($app.VersionInfo.ProductVersion.Split('+')[0] -cne $version) { throw "Expected a Moss $version build" }
$required = @('Moss.exe', 'Moss.dll', 'Moss.Core.dll', 'Velopack.dll', 'coreclr.dll', 'LICENSE', 'README.md',
    'Vortice.XAudio2.dll', 'Vortice.DirectX.dll', 'Vortice.Mathematics.dll',
    'SharpGen.Runtime.dll', 'SharpGen.Runtime.COM.dll')
foreach ($name in $required) {
    if (!(Get-Item -LiteralPath (Join-Path $stage $name)).Length) { throw "Missing publish file: $name" }
}

# A clean output directory keeps old local packages out of the stable feed.
$work = Join-Path ([IO.Path]::GetTempPath()) ('Moss-pack-' + [guid]::NewGuid().ToString('N'))
Push-Location -LiteralPath $root
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    dotnet tool restore --disable-parallel | Out-Host
    if ($LASTEXITCODE) { throw 'Could not restore the pinned Velopack CLI' }
    dotnet tool run vpk -- --skip-updates --legacyConsole pack --packId $id --packTitle Moss `
        --packAuthors 'Moss contributors' --packVersion $version --packDir $stage --mainExe Moss.exe `
        --runtime win-x64 --icon 'src/Moss.Windows/app.ico' --shortcuts StartMenuRoot `
        --outputDir $work --noPortable --delta none | Out-Host
    if ($LASTEXITCODE) { throw 'Windows installer packaging failed' }

    $index = Get-Content -LiteralPath (Join-Path $work $feed) -Raw | ConvertFrom-Json
    $entry = $index.Assets[0]
    $file = Get-Item -LiteralPath (Join-Path $work $package)
    if ($index.Assets.Count -ne 1 -or $entry.PackageId -cne $id -or $entry.Version -cne $version -or
        $entry.Type -cne 'Full' -or $entry.FileName -cne $package -or $entry.Size -ne $file.Length -or
        $entry.SHA256 -ne (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash) {
        throw "The stable feed does not match $package"
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead($file.FullName)
    try {
        $reader = [IO.StreamReader]::new($zip.GetEntry('lib/app/sq.version').Open())
        try { $metadata = ([xml]$reader.ReadToEnd()).package.metadata } finally { $reader.Dispose() }
        if ($metadata.id -cne $id -or $metadata.version -cne $version -or $metadata.channel -cne 'win' -or
            $metadata.rid -cne 'win-x64' -or $metadata.mainExe -cne 'Moss.exe' -or
            $metadata.shortcutLocations -cne 'StartMenuRoot' -or !$zip.GetEntry('lib/app/Squirrel.exe').Length) {
            throw "Unexpected package manifest or missing updater in $package"
        }
        foreach ($name in $required) {
            $stream = $zip.GetEntry("lib/app/$name").Open()
            try { $hash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash } finally { $stream.Dispose() }
            if ($hash -ne (Get-FileHash -LiteralPath (Join-Path $stage $name) -Algorithm SHA256).Hash) {
                throw "Packaged file differs from staged build: $name"
            }
        }
    } finally { $zip.Dispose() }

    $bootstrap = Get-Item -LiteralPath (Join-Path $work "$id-win-Setup.exe")
    if ($bootstrap.Length -le $file.Length) { throw 'Incomplete installer' }
    Rename-Item -LiteralPath $bootstrap.FullName -NewName $setup
    [IO.Directory]::CreateDirectory($output) | Out-Null
    foreach ($asset in $assets) {
        [IO.File]::Copy((Join-Path $work $asset), (Join-Path $output $asset))
        $asset
    }
} finally {
    Pop-Location
    if ((Test-Path -LiteralPath $work) -and (Resolve-Path -LiteralPath $work).Path -eq $work) {
        Remove-Item -LiteralPath $work -Recurse -Force
    }
}
