# Writes the data behind the task board's "Docker images released per day" chart: every image of every dataset in the
# registry, public and private, with the day it was first seen, in Arizona time.
#   {"schema":1,"images":{"postgres-chinook-0123456789ab":{"day":"2026-12-30","private":false}}}
# One image is one engine, dataset and fingerprint: the builds for x64 and ARM64 are the same image. A tag that is
# pushed again gets a new date in the registry, so the day of an image already in -PreviousPath is kept.
# Usage: pwsh -NoProfile -File Export-DockerReleases.ps1 -OutputPath images.json [-PreviousPath old-images.json]
# It reads with the gh command, which needs a token that may read both packages.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OutputPath,
    [string]$PreviousPath,
    [string]$Owner = 'StewartScottRogers'
)
$ErrorActionPreference = 'Stop'

$images = @{}
if ($PreviousPath -and (Test-Path -LiteralPath $PreviousPath) -and (Get-Item -LiteralPath $PreviousPath).Length) {
    $previous = Get-Content -LiteralPath $PreviousPath -Raw | ConvertFrom-Json -AsHashtable -DateKind String
    foreach ($name in $previous.images.Keys) { $images[$name] = $previous.images[$name] }
}

foreach ($package in @{ Name = 'scowl-nest'; Private = $false }, @{ Name = 'scowl-nest-private'; Private = $true }) {
    $lines = gh api --paginate "users/$Owner/packages/container/$($package.Name)/versions?per_page=100" `
        --jq '.[] | .created_at as $made | .metadata.container.tags[] | $made + " " + .'
    if ($LASTEXITCODE) {
        Write-Host "::warning::could not read the images of $($package.Name); what was known about them stays"
        continue
    }
    foreach ($line in $lines) {
        $made, $tag = $line -split ' ', 2
        if ($tag -notmatch '^((?:sqlserver|postgres|mariadb|mysql|firebird|oracle)-[a-z]+-[0-9a-f]{12})(-amd64|-arm64)?$') { continue }
        $name = $Matches[1]
        # gh gives the time with a Z, which PowerShell reads as UTC.
        $day = ([DateTimeOffset]::Parse($made, [cultureinfo]::InvariantCulture)).ToOffset([TimeSpan]::FromHours(-7)).ToString('yyyy-MM-dd')
        if (-not $images.ContainsKey($name) -or $day -lt $images[$name].day) {
            $images[$name] = @{ day = $day; private = $package.Private }
        }
    }
}

$sorted = [ordered]@{}
foreach ($name in $images.Keys | Sort-Object) { $sorted[$name] = [ordered]@{ day = $images[$name].day; private = [bool]$images[$name].private } }
$json = [ordered]@{ schema = 1; images = $sorted } | ConvertTo-Json -Depth 4 -Compress
[IO.File]::WriteAllText($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath), "$json`n")
