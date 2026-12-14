<#
.SYNOPSIS
    Builds Modelbouwer for a test round, with a fresh version number, without changing the project file.

.DESCRIPTION
    Visual Studio writes a new AssemblyVersion/FileVersion (yyyy.M.d.n) into Modelbouwer.csproj on every build.
    This script gives a command line build the same kind of version number, but passes it as a build property,
    so Modelbouwer.csproj stays untouched and no version change ends up in a commit.

    The build goes to Builds\Test\<Configuration>\net10.0-windows\Modelbouwer.exe, with its own obj folder,
    so it never interferes with the Visual Studio build in Builds\Debug.

.PARAMETER Configuration
    Debug (default) or Release.

.PARAMETER RunTests
    Also runs the unit tests (in their own output folder) before building the test version.

.EXAMPLE
    .\Tools\Build-TestVersion.ps1
    .\Tools\Build-TestVersion.ps1 -RunTests
#>
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [switch]$RunTests
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repo 'Modelbouwer\Modelbouwer.csproj'
$outRoot = Join-Path $repo 'Builds\Test\'
$objRoot = Join-Path $repo 'Builds\ObjTest\Modelbouwer\'
$exe = Join-Path $outRoot "$Configuration\net10.0-windows\Modelbouwer.exe"

# A running test version locks its files.
$running = Get-Process -Name Modelbouwer -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }
if ($running) {
    throw "The test version is still running ($exe). Close it and run the script again."
}

$projectBefore = Get-FileHash $project

if ($RunTests) {
    Write-Host "Running unit tests..."
    dotnet test (Join-Path $repo 'Modelbouwer.UnitTests\Modelbouwer.UnitTests.csproj') -nologo -v:minimal `
        "-p:BaseOutputPath=$(Join-Path $repo 'Builds\TestAlt\')"
    if ($LASTEXITCODE -ne 0) { throw 'Unit tests failed; no test version built.' }
}

# Version yyyy.M.d.n: n counts today's test and installer builds, shared with Installer\Build-Installer.ps1 (KAN-386)
$version = & (Join-Path $PSScriptRoot 'Reserve-BuildVersion.ps1')

Write-Host "Building Modelbouwer $version ($Configuration)..."
dotnet build $project -c $Configuration -nologo -v:minimal `
    "-p:BaseOutputPath=$outRoot" "-p:BaseIntermediateOutputPath=$objRoot" `
    "-p:AssemblyVersion=$version" "-p:FileVersion=$version"
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

if ((Get-FileHash $project).Hash -ne $projectBefore.Hash) {
    Write-Warning 'Modelbouwer.csproj changed during the build; the version number in it should stay untouched.'
}

$built = (Get-Item $exe).VersionInfo.FileVersion
Write-Host ''
Write-Host "Test version ready: $exe"
Write-Host "Version: $built"
