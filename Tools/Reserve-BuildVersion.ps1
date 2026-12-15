<#
.SYNOPSIS
    Reserves the next yyyy.M.d.n version for a local build (KAN-386).

.DESCRIPTION
    Shared by Tools\Build-TestVersion.ps1 and Installer\Build-Installer.ps1, so a test version and an installer never
    get the same number on one day. n counts today's builds. The counter file stays opened exclusively while the script
    reads, raises and writes it, so two builds started at the same time each get their own number. The number is taken
    before the build: a failed build skips a number, which is harmless.

.OUTPUTS
    The reserved version, such as 2026.12.14.5.
#>
param(
    [string]$CounterFile = (Join-Path (Split-Path -Parent $PSScriptRoot) 'Builds\Test\build-counter.txt'),
    # For tests; by default today, read only once the counter is locked (a build that waited past midnight
    # must not take a number of the previous day again)
    [Nullable[datetime]]$Date,
    [int]$TimeoutSeconds = 30
)

$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $CounterFile) | Out-Null

$deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
while ($true) {
    try {
        $stream = [IO.File]::Open($CounterFile, [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
        break
    }
    catch {
        # Only "file in use" is worth a retry; PowerShell wraps it in a MethodInvocationException
        if ($_.Exception.GetBaseException() -isnot [IO.IOException]) { throw }
        if ([DateTime]::UtcNow -gt $deadline) { throw "The version counter $CounterFile stays in use by another build." }
        Start-Sleep -Milliseconds 200
    }
}

try {
    $reader = New-Object IO.StreamReader($stream, [Text.Encoding]::ASCII, $false, 1024, $true)
    $last = $reader.ReadToEnd().Trim()
    $reader.Dispose()

    $day = if ($null -ne $Date) { $Date } else { Get-Date }
    $datePart = '{0}.{1}.{2}' -f $day.Year, $day.Month, $day.Day
    $n = 1
    if ($last -match '^(\d+\.\d+\.\d+)\.(\d+)$' -and $Matches[1] -eq $datePart) { $n = [int]$Matches[2] + 1 }
    $version = "$datePart.$n"

    $bytes = [Text.Encoding]::ASCII.GetBytes($version)
    $stream.SetLength(0)
    $stream.Write($bytes, 0, $bytes.Length)
    $stream.Flush()
}
finally {
    $stream.Dispose()
}

$version
