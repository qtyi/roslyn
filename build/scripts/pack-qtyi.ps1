# Builds the Qtyi Roslyn NuGet package family for the current
# <version>-internals-visible-from branch from src/NuGet/Qtyi/*.nuspec.
#
# The 2.x branches describe official packages with src/NuGet/*.nuspec. This
# script packs the parallel Qtyi nuspecs through src/NuGet/Qtyi/QtyiPack.csproj
# and build/Targets/QtyiPackaging.targets, using the branch's existing
# Binaries\<Configuration> build output as the package source.
[CmdletBinding()]
param(
    [string]$Configuration = 'Debug',
    [string]$OutputDirectory,
    [string]$DotNet = 'dotnet',
    [string[]]$RestoreSources = @(),
    [switch]$NoRestore
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$branch = (& git -C $repoRoot rev-parse --abbrev-ref HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $branch -notmatch '^(?<version>[0-9]+\.[0-9]+\.[0-9]+)-internals-visible-from$') {
    throw "pack-qtyi.ps1 must run on a <version>-internals-visible-from branch (current: '$branch')."
}
$version = $Matches['version']
if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $repoRoot "Binaries\NuGet\Qtyi\$Configuration"
}
$basePath = Join-Path $repoRoot "Binaries\$Configuration"
if (-not (Test-Path $basePath)) {
    throw "Roslyn build output not found: $basePath. Build the branch with '-c $Configuration' first."
}
$packProject = Join-Path $repoRoot 'src\NuGet\Qtyi\QtyiPack.csproj'
$nuspecDirectory = Join-Path $repoRoot 'src\NuGet\Qtyi'
if (-not (Test-Path $packProject)) {
    throw "Qtyi packaging helper not found: $packProject"
}

$commit = (& git -C $repoRoot rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $commit -notmatch '^[0-9a-f]{40}$') {
    throw "Unable to determine the current commit of '$branch'."
}

New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null

if (-not $NoRestore) {
    $restoreArgs = @('restore', $packProject, '--nologo')
    foreach ($source in $RestoreSources) {
        $restoreArgs += @('--source', $source)
    }
    & $DotNet @restoreArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Restore failed for $packProject"
    }
}

# Same order as the 5.13 packaging script: component packages first, metapackages
# next, and the build-time toolset last.
$packageIds = @(
    'Qtyi.Roslyn.InternalsVisibleFrom.Common',
    'Qtyi.Roslyn.InternalsVisibleFrom.CSharp',
    'Qtyi.Roslyn.InternalsVisibleFrom.VisualBasic',
    'Qtyi.Roslyn.InternalsVisibleFrom.Workspaces',
    'Qtyi.Roslyn.InternalsVisibleFrom.Workspaces.CSharp',
    'Qtyi.Roslyn.InternalsVisibleFrom.Workspaces.VisualBasic',
    'Qtyi.Roslyn.InternalsVisibleFrom.Compilers',
    'Qtyi.Roslyn.InternalsVisibleFrom',
    'Qtyi.Roslyn.InternalsVisibleFrom.Compilers.Toolset'
)
$found = @(Get-ChildItem -Path $nuspecDirectory -Filter 'Qtyi.Roslyn.InternalsVisibleFrom*.nuspec')
if ($found.Count -ne $packageIds.Count) {
    throw "Expected $($packageIds.Count) Qtyi nuspec files in '$nuspecDirectory', found $($found.Count)."
}

foreach ($packageId in $packageIds) {
    $nuspec = Join-Path $nuspecDirectory "$packageId.nuspec"
    if (-not (Test-Path $nuspec)) {
        throw "Qtyi nuspec not found: $nuspec"
    }

    # Remove an existing package for this version first; otherwise an incremental
    # pack may keep a stale package.
    Get-ChildItem -Path $OutputDirectory -Filter "$packageId.$version.nupkg" -ErrorAction SilentlyContinue | Remove-Item -Force

    $packArgs = @(
        'pack', $packProject, '--no-restore', '--no-build', '-c', $Configuration, '--nologo',
        '--output', $OutputDirectory,
        '-p:QtyiPackaging=true',
        "-p:QtyiNuspecFile=$nuspec",
        "-p:QtyiPackageVersion=$version",
        "-p:QtyiRepositoryBranch=$branch",
        "-p:QtyiRepositoryCommit=$commit",
        "-p:NuspecBasePath=$basePath"
    )
    & $DotNet @packArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Pack failed for $packageId"
    }
}

Write-Host "Qtyi packages written to $OutputDirectory"
