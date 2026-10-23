[CmdletBinding()]
param(
    [switch]$Preview,
    [string]$Database = 'warehouse_demo',
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repoRoot 'LMCIS-1DG4.sln'
$project = Join-Path $repoRoot 'Warehouse.Tools/Warehouse.Tools.csproj'

function Find-MSBuild {
    if ($env:MSBUILD_EXE_PATH -and (Test-Path -LiteralPath $env:MSBUILD_EXE_PATH)) {
        return $env:MSBUILD_EXE_PATH
    }

    $command = Get-Command msbuild.exe -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }

    $knownPaths = @(
        'C:\Program Files\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\MSBuild.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\MSBuild.exe',
        'C:\Program Files (x86)\Microsoft Visual Studio\2019\BuildTools\MSBuild\Current\Bin\MSBuild.exe',
        'C:\Program Files (x86)\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\MSBuild.exe'
    )
    foreach ($path in $knownPaths) {
        if (Test-Path -LiteralPath $path) { return $path }
    }

    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path -LiteralPath $vswhere) {
        $found = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
        if ($found -and (Test-Path -LiteralPath $found)) { return $found }
    }

    return $null
}

$msbuild = Find-MSBuild
if (-not $msbuild) {
    [Console]::Error.WriteLine('MSBuild was not found. Install Visual Studio Build Tools or set MSBUILD_EXE_PATH.')
    exit 1
}

& $msbuild $solution /t:Restore /p:RestorePackagesConfig=true "/p:Configuration=$Configuration" /v:minimal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $msbuild $project /t:Build "/p:Configuration=$Configuration" /v:minimal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$tool = Join-Path $repoRoot "Warehouse.Tools/bin/$Configuration/Warehouse.Tools.exe"
if (-not (Test-Path -LiteralPath $tool)) {
    [Console]::Error.WriteLine('The demo tool executable was not produced by the build.')
    exit 1
}

if ($Preview) {
    & $tool 'preview-demo'
} else {
    & $tool 'seed-demo' '--database' $Database
}
exit $LASTEXITCODE
