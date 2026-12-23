# Builds the Qtyi Roslyn NuGet package family for the current
# <version>-internals-visible-from branch from src/NuGet/Qtyi/*.nuspec.
#
# The 2.3.0-2.6.1 branches predate Arcade: official packages are described by
# src/NuGet/*.nuspec and packed from Binaries\<Configuration> by BuildNuGets.csx using
# the branch's pinned NuGet.exe 4.1/4.3. Those old NuGet versions reject the confirmed
# Qtyi metadata (<license type="expression"> and repository branch/commit), so this
# script uses a pinned NuGet.exe 6.14.0. When -NuGetExe is not supplied it is downloaded
# on first use into the gitignored Binaries\Tools directory.
#
# Third-party dependency versions are read from build/Targets/Packages.props and
# build/Targets/FixedPackages.props, mirroring BuildNuGets.csx. Use -Package to pack a
# subset (wildcards allowed, e.g. -Package '*Compilers.Toolset').
[CmdletBinding()]
param(
    [string]$Configuration = 'Debug',
    [string]$BasePath,
    [string]$OutputDirectory,
    [string]$NuGetExe,
    [string]$Package,
    [switch]$NoDownload
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

$nugetVersion = '6.14.0'
$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$nuspecDirectory = Join-Path $repoRoot 'src\NuGet\Qtyi'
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

$branchOutput = & git -C $repoRoot rev-parse --abbrev-ref HEAD
if ($LASTEXITCODE -ne 0) {
    throw "Unable to determine the current git branch of '$repoRoot'."
}
$branch = ($branchOutput | Out-String).Trim()
if ($branch -notmatch '^(?<version>[0-9]+\.[0-9]+\.[0-9]+)-internals-visible-from$') {
    throw "pack-qtyi.ps1 must run on a <version>-internals-visible-from branch (current: '$branch')."
}
$version = $Matches['version']

$commitOutput = & git -C $repoRoot rev-parse HEAD
if ($LASTEXITCODE -ne 0) {
    throw "Unable to determine the current commit of '$branch'."
}
$commit = ($commitOutput | Out-String).Trim()
if ($commit -notmatch '^[0-9a-f]{40}$') {
    throw "Unexpected commit id for '$branch': '$commit'."
}

if (-not $BasePath) {
    $BasePath = Join-Path $repoRoot "Binaries\$Configuration"
}
if (-not (Test-Path -LiteralPath $BasePath -PathType Container)) {
    throw "Roslyn build output not found: $BasePath. Build the branch with '-c $Configuration' first or pass -BasePath."
}
$BasePath = (Resolve-Path -LiteralPath $BasePath).Path

if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $repoRoot "Binaries\NuGet\Qtyi\$Configuration"
}
if (-not (Test-Path -LiteralPath $OutputDirectory -PathType Container)) {
    New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
}
$OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path

if (-not $NuGetExe) {
    $NuGetExe = Join-Path $repoRoot "Binaries\Tools\NuGet.Qtyi.$nugetVersion.exe"
    if (-not (Test-Path -LiteralPath $NuGetExe -PathType Leaf)) {
        if ($NoDownload) {
            throw "NuGet.exe $nugetVersion for Qtyi packing not found at '$NuGetExe'. Pass -NuGetExe or omit -NoDownload."
        }
        $toolsDirectory = Split-Path -Parent $NuGetExe
        if (-not (Test-Path -LiteralPath $toolsDirectory -PathType Container)) {
            New-Item -ItemType Directory -Force -Path $toolsDirectory | Out-Null
        }
        $downloadUrl = "https://dist.nuget.org/win-x86-commandline/v$nugetVersion/NuGet.exe"
        $temporaryPath = "$NuGetExe.download"
        Write-Host "Downloading NuGet.exe $nugetVersion to $NuGetExe"
        try {
            (New-Object System.Net.WebClient).DownloadFile($downloadUrl, $temporaryPath)
            Move-Item -LiteralPath $temporaryPath -Destination $NuGetExe -Force
        }
        finally {
            if (Test-Path -LiteralPath $temporaryPath) {
                Remove-Item -LiteralPath $temporaryPath -Force
            }
        }
    }
}
else {
    if (-not (Test-Path -LiteralPath $NuGetExe -PathType Leaf)) {
        throw "NuGet.exe not found: $NuGetExe"
    }
    $NuGetExe = (Resolve-Path -LiteralPath $NuGetExe).Path
}

$versionProperties = @{}
foreach ($propsName in @('Packages.props', 'FixedPackages.props')) {
    $propsPath = Join-Path $repoRoot "build\Targets\$propsName"
    if (-not (Test-Path -LiteralPath $propsPath -PathType Leaf)) {
        throw "Dependency version file not found: $propsPath"
    }
    [xml]$propsDocument = Get-Content -LiteralPath $propsPath -Raw -Encoding UTF8
    foreach ($node in $propsDocument.SelectNodes('//*')) {
        if ($node.LocalName -like '*Version') {
            $versionProperties[$node.LocalName] = ([string]$node.InnerText).Trim()
        }
    }
}

$additionalFilesPath = Join-Path $repoRoot 'build\NuGetAdditionalFiles'
$builtInProperties = @{
    'version' = $version
    'repositoryBranch' = $branch
    'repositoryCommit' = $commit
    'additionalFilesPath' = $additionalFilesPath
    'thirdPartyNoticesPath' = (Join-Path $additionalFilesPath 'ThirdPartyNotices.rtf')
}

$nuspecFiles = @(Get-ChildItem -LiteralPath $nuspecDirectory -Filter '*.nuspec' -File)
if ($nuspecFiles.Count -ne $packageIds.Count) {
    throw "Expected $($packageIds.Count) Qtyi nuspec files in '$nuspecDirectory', found $($nuspecFiles.Count)."
}
if ($Package) {
    $packageIds = @($packageIds | Where-Object { $_ -like $Package })
    if ($packageIds.Count -eq 0) {
        throw "No Qtyi package matches '$Package'."
    }
}

# Resolve every $property$ used by the selected nuspecs. $version$, repository metadata
# and the NuGetAdditionalFiles paths come from this script; all other properties are
# third-party dependency versions from the branch's MSBuild props files.
$tokenPattern = [regex]'\$([A-Za-z_][A-Za-z0-9_]*)\$'
$properties = @{}
foreach ($packageId in $packageIds) {
    $nuspecPath = Join-Path $nuspecDirectory "$packageId.nuspec"
    if (-not (Test-Path -LiteralPath $nuspecPath -PathType Leaf)) {
        throw "Qtyi nuspec not found: $nuspecPath"
    }
    $content = Get-Content -LiteralPath $nuspecPath -Raw -Encoding UTF8
    foreach ($match in $tokenPattern.Matches($content)) {
        $name = $match.Groups[1].Value
        if ($builtInProperties.ContainsKey($name)) {
            $properties[$name] = $builtInProperties[$name]
        }
        elseif ($versionProperties.ContainsKey($name)) {
            $properties[$name] = $versionProperties[$name]
        }
        else {
            throw "Nuspec property '`$$name`$' used by '$packageId' is not defined by pack-qtyi.ps1, build\Targets\Packages.props or build\Targets\FixedPackages.props."
        }
    }
}
foreach ($entry in $properties.GetEnumerator()) {
    if ($entry.Value -match '\$\(') {
        throw "Nuspec property '$($entry.Key)' resolves to an unevaluated MSBuild expression: '$($entry.Value)'."
    }
}

$propArgs = @()
foreach ($name in ($properties.Keys | Sort-Object)) {
    $propArgs += @('-Prop', "$name=$($properties[$name])")
}

Write-Host "Packing Qtyi Roslyn $version packages from $BasePath to $OutputDirectory"
foreach ($packageId in $packageIds) {
    $nuspecPath = Join-Path $nuspecDirectory "$packageId.nuspec"
    $packagePath = Join-Path $OutputDirectory "$packageId.$version.nupkg"
    if (Test-Path -LiteralPath $packagePath -PathType Leaf) {
        Remove-Item -LiteralPath $packagePath -Force
    }

    $packArgs = @(
        'pack', $nuspecPath,
        '-BasePath', $BasePath,
        '-OutputDirectory', $OutputDirectory,
        '-NonInteractive'
    ) + $propArgs

    # NuGet.exe 6.14.0 can transiently fail with "The type initializer for
    # 'NuGet.Packaging.Licenses.NuGetLicenseData' threw an exception" while reading
    # its embedded license data (observed right after the executable was first
    # written to disk). Retry once; deterministic failures will fail again.
    $attempt = 1
    while ($true) {
        & $NuGetExe @packArgs
        if ($LASTEXITCODE -eq 0) {
            break
        }
        if ($attempt -ge 2) {
            throw "Pack failed for $packageId"
        }
        Write-Warning "NuGet pack failed for $packageId (attempt $attempt of 2); retrying once."
        $attempt++
        Start-Sleep -Milliseconds 500
        if (Test-Path -LiteralPath $packagePath -PathType Leaf) {
            Remove-Item -LiteralPath $packagePath -Force
        }
    }
    if (-not (Test-Path -LiteralPath $packagePath -PathType Leaf)) {
        throw "Expected package was not created: $packagePath"
    }
}

Write-Host "Qtyi packages written to $OutputDirectory"
