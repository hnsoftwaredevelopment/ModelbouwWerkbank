<#
.SYNOPSIS
    The version of a new release (KAN-301): YY.MM.DD.xxx, for example 26.12.03.001.

.DESCRIPTION
    Year, month and day of today in Dutch time, month and day with a leading zero, and a sequence number of three
    digits that counts the releases of that day. The number follows from the existing git tags of that day, so two
    releases on one day get 001 and 002.

    Windows stores a file version as numbers, so the exe gets the same version without leading zeros (26.12.3.1).

    Output: Name (26.12.03.001, for tag, release and installer) and Number (26.12.3.1, for the exe). In GitHub Actions
    both are also written to GITHUB_OUTPUT as name= and number=.

.PARAMETER Date
    The date of the release; default today in Dutch time (W. Europe Standard Time).

.PARAMETER Tags
    The existing tags; default the tags of the git repository.

.EXAMPLE
    .\Tools\Get-ReleaseVersion.ps1
#>
param(
    [datetime]$Date = [TimeZoneInfo]::ConvertTimeBySystemTimeZoneId( [datetime]::UtcNow, 'W. Europe Standard Time' ),
    [string[]]$Tags = @( git tag --list )
)

$ErrorActionPreference = 'Stop'

$day = $Date.ToString( 'yy.MM.dd', [Globalization.CultureInfo]::InvariantCulture )
$pattern = '^' + [regex]::Escape( $day ) + '\.(\d{3})$'

$last = 0
foreach ( $tag in $Tags ) {
    if ( $tag -match $pattern ) { $last = [Math]::Max( $last, [int]$Matches[1] ) }
}

$sequence = $last + 1
if ( $sequence -gt 999 ) { throw "More than 999 releases on $day." }

$name = '{0}.{1:000}' -f $day, $sequence
$number = '{0}.{1}.{2}.{3}' -f [int]$Date.ToString( 'yy' ), $Date.Month, $Date.Day, $sequence

if ( $env:GITHUB_OUTPUT ) {
    "name=$name" | Out-File -FilePath $env:GITHUB_OUTPUT -Append -Encoding utf8
    "number=$number" | Out-File -FilePath $env:GITHUB_OUTPUT -Append -Encoding utf8
}

[pscustomobject]@{ Name = $name; Number = $number }
