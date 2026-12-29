# Requires PowerShell 7 and the .NET 10 SDK on Windows x64.
[CmdletBinding()]
param(
    [string]$OutputRoot,
    [switch]$ShellTests,
    [switch]$NoLaunch,
    [ValidatePattern('^[A-Za-z]$')][string]$CrossDrive
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
if (-not $OutputRoot) { $OutputRoot = Join-Path $root 'artifacts' }
$out = [IO.Path]::GetFullPath($OutputRoot)
$version = ([xml](Get-Content -LiteralPath (Join-Path $root 'Directory.Build.props') -Raw)).Project.PropertyGroup.Version
$packageName = "DropPocket-$version-win-x64"
$package = Join-Path $out $packageName
$zip = Join-Path $out "$packageName.zip"
if ((Test-Path -LiteralPath $package) -or (Test-Path -LiteralPath $zip)) {
    throw 'That output already exists. Use a fresh -OutputRoot path.'
}
if ($CrossDrive -and -not $ShellTests) { throw 'Use -ShellTests together with -CrossDrive.' }
function Invoke-DropPocketDotnet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet command failed ($LASTEXITCODE)" }
}

Push-Location -LiteralPath $root
try {
    $test = @('run','--project','tests/DropPocket.Tests','-c','Release','--')
    $test += @('--render',(Join-Path $out 'screens'))
    if ($ShellTests) { $test += '--shell' }
    if ($CrossDrive) { $test += @('--cross-drive',$CrossDrive) }
    Invoke-DropPocketDotnet @test
    Invoke-DropPocketDotnet publish src/DropPocket/DropPocket.csproj -c Release -r win-x64 --self-contained true '-p:PublishSingleFile=true' '-p:DebugType=None' -o $package
    $exe = Join-Path $package 'DropPocket.exe'
    if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Missing single-file app' }
    $info = Get-Content -LiteralPath 'src/DropPocket/obj/project.assets.json' -Raw | ConvertFrom-Json -AsHashtable
    $licenses = Join-Path $package 'licenses'
    New-Item -ItemType Directory -Path $licenses | Out-Null
    $dependencies = $info.project.frameworks.Values | ForEach-Object { $_.downloadDependencies }
    foreach ($name in @('Microsoft.NETCore.App.Runtime.win-x64','Microsoft.WindowsDesktop.App.Runtime.win-x64')) {
        $entry = $dependencies | Where-Object { $_.name -eq $name } | Select-Object -First 1
        if ($entry.version -notmatch '(\d+\.\d+\.\d+)') { throw "Could not resolve $name" }
        $runtime = $Matches[1]
        $pack = $info.packageFolders.Keys | ForEach-Object {
            Join-Path $_ "$($name.ToLowerInvariant())/$runtime"
        } | Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
        if (-not $pack) { throw "Missing runtime notices folder for $name" }
        $notices = Get-ChildItem -LiteralPath $pack -File | Where-Object { $_.Name -match '^(LICENSE|THIRD-PARTY-NOTICES)(\.txt)?$' }
        if (-not $notices) { throw "Missing license for $name" }
        foreach ($item in $notices) {
            Copy-Item -LiteralPath $item.FullName -Destination (Join-Path $licenses "$name.$runtime-$($item.Name)")
        }
    }
    Copy-Item -LiteralPath 'LICENSE' -Destination (Join-Path $licenses 'DropPocket-MIT.txt')
    Copy-Item -LiteralPath 'docs/快速上手.txt' -Destination $package
    Copy-Item -LiteralPath 'examples' -Destination (Join-Path $package '试用样例') -Recurse
    New-Item -ItemType Directory -Path (Join-Path $package '试用样例/03-接收位置') | Out-Null
    [IO.Compression.ZipFile]::CreateFromDirectory($package,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
    $verification = Join-Path $out ('verify-'+[Guid]::NewGuid().ToString('N'))
    [IO.Compression.ZipFile]::ExtractToDirectory($zip,$verification)
    $copy = Join-Path $verification "$packageName/DropPocket.exe"
    if ((Get-FileHash -LiteralPath $exe).Hash -ne (Get-FileHash -LiteralPath $copy).Hash) { throw 'Different EXE after extraction' }
    if (!$NoLaunch) {
        Invoke-DropPocketDotnet run --project tests/DropPocket.Tests -c Release --no-build -- --portable $copy
    } else {
        Write-Output 'Archive checked without launching the app (-NoLaunch).'
    }
    $sum = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
    "$sum  $packageName.zip" | Set-Content -LiteralPath "$zip.sha256" -Encoding ascii
    Write-Output "Verified $zip"
}
finally { Pop-Location }
