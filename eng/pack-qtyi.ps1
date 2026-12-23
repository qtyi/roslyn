# Builds the Qtyi Roslyn NuGet package family for the current
# <version>-internals-visible-from branch using QtyiPackaging.targets.
[CmdletBinding()]
param(
    [string]$Configuration = 'Debug',
    [string]$OutputDirectory,
    [switch]$NoRestore,
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$branch = (& git -C $repoRoot rev-parse --abbrev-ref HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $branch -notmatch '^(?<version>[0-9]+\.[0-9]+\.[0-9]+)-internals-visible-from$') {
    throw "pack-qtyi.ps1 must run on a <version>-internals-visible-from branch (current: '$branch')."
}
$version = $Matches['version']
if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $repoRoot 'artifacts\nuget-qtyi'
}
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null

# 3.0.0 predates Microsoft.Net.Compilers.Toolset (introduced in 3.1.0); its official
# counterpart is the legacy Microsoft.Net.Compilers package, mapped to the Toolset Qtyi package.
$projects = @(
    'src\Compilers\Core\Portable\Microsoft.CodeAnalysis.csproj',
    'src\Compilers\CSharp\Portable\Microsoft.CodeAnalysis.CSharp.csproj',
    'src\Compilers\VisualBasic\Portable\Microsoft.CodeAnalysis.VisualBasic.vbproj',
    'src\Workspaces\Core\Portable\Microsoft.CodeAnalysis.Workspaces.csproj',
    'src\Workspaces\CSharp\Portable\Microsoft.CodeAnalysis.CSharp.Workspaces.csproj',
    'src\Workspaces\VisualBasic\Portable\Microsoft.CodeAnalysis.VisualBasic.Workspaces.vbproj',
    'src\NuGet\Microsoft.CodeAnalysis.Compilers.Package.csproj',
    'src\NuGet\Microsoft.CodeAnalysis.Package.csproj',
    'src\NuGet\Microsoft.Net.Compilers\Microsoft.Net.Compilers.Package.csproj'
)

$properties = @(
    '-p:QtyiPackaging=true',
    "-p:QtyiPackageVersion=$version",
    "-p:QtyiRepositoryBranch=$branch",
    "-p:PackageOutputPath=$OutputDirectory"
)

foreach ($project in $projects) {
    $projectPath = Join-Path $repoRoot $project
    if (-not (Test-Path $projectPath)) {
        throw "Package project not found: $projectPath"
    }

    if (-not $NoRestore) {
        & dotnet restore $projectPath @properties --nologo
        if ($LASTEXITCODE -ne 0) {
            throw "Restore failed for $project"
        }
    }

    # Remove an existing package for this version first; otherwise the incremental
    # pack target may skip GenerateNuspec and reuse stale metadata/dependencies.
    $packageId = switch -Wildcard ($project) {
        '*Microsoft.CodeAnalysis.Workspaces.csproj' { 'Qtyi.Roslyn.InternalsVisibleFrom.Workspaces' }
        '*Microsoft.CodeAnalysis.CSharp.Workspaces.csproj' { 'Qtyi.Roslyn.InternalsVisibleFrom.Workspaces.CSharp' }
        '*Microsoft.CodeAnalysis.VisualBasic.Workspaces.vbproj' { 'Qtyi.Roslyn.InternalsVisibleFrom.Workspaces.VisualBasic' }
        '*Microsoft.CodeAnalysis.CSharp.csproj' { 'Qtyi.Roslyn.InternalsVisibleFrom.CSharp' }
        '*Microsoft.CodeAnalysis.VisualBasic.vbproj' { 'Qtyi.Roslyn.InternalsVisibleFrom.VisualBasic' }
        '*Microsoft.CodeAnalysis.csproj' { 'Qtyi.Roslyn.InternalsVisibleFrom.Common' }
        '*Microsoft.CodeAnalysis.Compilers.Package.csproj' { 'Qtyi.Roslyn.InternalsVisibleFrom.Compilers' }
        '*Microsoft.CodeAnalysis.Package.csproj' { 'Qtyi.Roslyn.InternalsVisibleFrom' }
        '*Microsoft.Net.Compilers.Package.csproj' { 'Qtyi.Roslyn.InternalsVisibleFrom.Compilers.Toolset' }
    }
    Get-ChildItem -Path $OutputDirectory -Filter "$packageId.$version.nupkg" -ErrorAction SilentlyContinue | Remove-Item -Force

    $packArgs = @('pack', $projectPath, '-c', $Configuration, '--no-restore') + $properties + @('--nologo')
    if ($NoBuild) { $packArgs += '--no-build' }
    & dotnet @packArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Pack failed for $project"
    }
}

Write-Host "Qtyi packages written to $OutputDirectory"
