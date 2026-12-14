[CmdletBinding()]
param(
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',

    [string]$InnoCompilerPath = $env:INNO_SETUP_COMPILER,

    # Leave empty for a fresh yyyy.M.d.n number; n counts today's test and installer builds together.
    [ValidatePattern('^$|^\d+\.\d+\.\d+\.\d+$')]
    [string]$Version,

    # Release name with leading zeros, such as 26.12.03.001 (KAN-301), for the setup title and file name.
    # Default: the version of the executable.
    [ValidatePattern('^$|^\d+(\.\d+){1,3}$')]
    [string]$VersionName,

    [switch]$SkipPublish,
    [switch]$Clean
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$projectPath = Join-Path $repoRoot 'Modelbouwer\Modelbouwer.csproj'
$buildRoot = Join-Path $repoRoot 'Builds'
$publishDir = Join-Path $buildRoot 'Publish\win-x64'
$installerDir = Join-Path $buildRoot 'Installer'
$releaseDir = Join-Path $buildRoot 'Release'
$mainScript = Join-Path $PSScriptRoot 'Main.iss'

if ([string]::IsNullOrWhiteSpace($InnoCompilerPath)) {
    $defaultCompiler = 'C:\Program Files\Inno Setup 7\ISCC.exe'
    if (Test-Path -LiteralPath $defaultCompiler -PathType Leaf) {
        $InnoCompilerPath = $defaultCompiler
    }
}
if ([string]::IsNullOrWhiteSpace($InnoCompilerPath) -or -not (Test-Path -LiteralPath $InnoCompilerPath -PathType Leaf)) {
    throw 'Inno Setup 7 compiler not found. Supply -InnoCompilerPath or set INNO_SETUP_COMPILER.'
}
if ($Clean) {
    foreach ($directory in @($publishDir, $installerDir, $releaseDir)) {
        if (Test-Path -LiteralPath $directory) {
            Remove-Item -LiteralPath $directory -Recurse -Force
        }
    }
}
New-Item -ItemType Directory -Force -Path $publishDir, $installerDir, $releaseDir | Out-Null

if (-not $SkipPublish) {
    # A running Modelbouwer from the publish folder locks its files; dotnet publish then fails with an unclear bundle error.
    $publishedExe = Join-Path $publishDir 'Modelbouwer.exe'
    $running = Get-Process -Name Modelbouwer -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $publishedExe }
    if ($running) {
        throw "Modelbouwer is still running from the publish folder ($publishedExe). Close it and run the script again."
    }

    # The version goes in as a build property, so Modelbouwer.csproj stays untouched.
    # The counter is shared with Tools\Build-TestVersion.ps1, so a number is never used twice on one day.
    $counterFile = Join-Path $buildRoot 'Test\build-counter.txt'
    $countVersion = [string]::IsNullOrWhiteSpace($Version)
    if ($countVersion) {
        $today = Get-Date
        $datePart = '{0}.{1}.{2}' -f $today.Year, $today.Month, $today.Day
        $n = 1
        if (Test-Path -LiteralPath $counterFile) {
            $last = (Get-Content -LiteralPath $counterFile -Raw).Trim()
            if ($last -match '^(\d+\.\d+\.\d+)\.(\d+)$' -and $Matches[1] -eq $datePart) { $n = [int]$Matches[2] + 1 }
        }
        $Version = "$datePart.$n"
    }
    $projectBefore = Get-FileHash -LiteralPath $projectPath

    Write-Host "Publishing Modelbouwer $Version ($Configuration)..."
    & dotnet publish $projectPath `
        --configuration $Configuration `
        --runtime win-x64 `
        --self-contained false `
        --output $publishDir `
        /p:PublishSingleFile=true `
        /p:PublishReadyToRun=true `
        "/p:AssemblyVersion=$Version" `
        "/p:FileVersion=$Version" `
        "/p:InformationalVersion=$(if ([string]::IsNullOrWhiteSpace($VersionName)) { $Version } else { $VersionName })" `
        /p:IncludeSourceRevisionInInformationalVersion=false
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE." }

    if ((Get-FileHash -LiteralPath $projectPath).Hash -ne $projectBefore.Hash) {
        Write-Warning 'Modelbouwer.csproj changed during the publish; the version number in it should stay untouched.'
    }
    if ($countVersion) {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $counterFile) | Out-Null
        Set-Content -LiteralPath $counterFile -Value $Version -Encoding ascii
    }
}

$mainExecutable = 'Modelbouwer.exe'
$mainExecutablePath = Join-Path $publishDir $mainExecutable
if (-not (Test-Path -LiteralPath $mainExecutablePath -PathType Leaf)) {
    throw "Expected executable '$mainExecutable' was not found in '$publishDir'. Run without -SkipPublish first."
}

# The installer takes the version of the executable it packs, also with -SkipPublish.
# (PowerShell names are case-insensitive: $version below replaces the -Version parameter.)
$requestedVersion = $Version
$version = (Get-Item -LiteralPath $mainExecutablePath).VersionInfo.FileVersion
if ([string]::IsNullOrWhiteSpace($version)) { throw "The file version of '$mainExecutablePath' is missing." }
if (-not [string]::IsNullOrWhiteSpace($requestedVersion) -and $requestedVersion -ne $version) {
    throw "-Version $requestedVersion does not match the published executable ($version). Run without -SkipPublish."
}
$versionName = if ([string]::IsNullOrWhiteSpace($VersionName)) { $version } else { $VersionName }

$isccArguments = @(
    "/DPublishDir=$publishDir",
    "/DOutputDir=$installerDir",
    "/DProductVersion=$version",
    "/DProductVersionName=$versionName",
    "/DMainExecutable=$mainExecutable",
    $mainScript
)
& $InnoCompilerPath @isccArguments
if ($LASTEXITCODE -ne 0) { throw "ISCC.exe failed with exit code $LASTEXITCODE." }

$installer = Get-ChildItem -LiteralPath $installerDir -Filter "ModelbouwerSetup-$versionName.exe" -File | Select-Object -First 1
if ($null -eq $installer) { throw "Expected installer ModelbouwerSetup-$versionName.exe was not created." }

$hash = Get-FileHash -LiteralPath $installer.FullName -Algorithm SHA256
"$($hash.Hash) *$($installer.Name)" | Set-Content -LiteralPath (Join-Path $releaseDir "$($installer.Name).sha256") -Encoding ascii
$manifest = [ordered]@{
    product = 'Modelbouwer'
    version = $version
    versionName = $versionName
    runtimeIdentifier = 'win-x64'
    deployment = 'framework-dependent'
    dotNetDesktopRuntime = '10.0'
    installer = $installer.Name
    sha256 = $hash.Hash
    createdUtc = [DateTime]::UtcNow.ToString('o')
}
$manifest | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $releaseDir 'release-manifest.json') -Encoding utf8
Copy-Item -LiteralPath $installer.FullName -Destination (Join-Path $releaseDir $installer.Name) -Force

Write-Host "Installer created: $($installer.FullName)"
Write-Host "Release manifest: $(Join-Path $releaseDir 'release-manifest.json')"
