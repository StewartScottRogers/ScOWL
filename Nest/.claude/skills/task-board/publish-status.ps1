<#
.SYNOPSIS
    Publishes which tasks are being worked on, as status.json on the branch 'board'.

.DESCRIPTION
    The factory tour (https://www.ohreallymedia.com/factory/) reads the file. It believes
    a report for 30 minutes, so one that nobody renews stops counting by itself.

      (nothing)  Publishes once.
      -Watch     Publishes every few minutes for two hours, then says that work has ended.
                 Prints only failures. Start it again while work goes on.
      -End       Says that work has ended.

    A task counts while a branch on GitHub that is named after it has it in Tasks/Doing, or
    in Tasks/Done and not merged yet. Without such a task, the state is 'ended'.

    The branch holds one commit, which every run replaces with a force push. The checkout
    is never touched. Everything published is already public on the task's branch.

    Keep this file ASCII only: Windows PowerShell 5.1 reads it in the system's code page.

.EXAMPLE
    pwsh .claude/skills/task-board/publish-status.ps1 -Watch
#>
[CmdletBinding()]
param(
    [switch] $Watch,
    [switch] $End,
    [ValidateRange(1, 25)] [int] $EveryMinutes = 5,
    [ValidateRange(1, 720)] [int] $ForMinutes = 120
)

$ErrorActionPreference = 'Stop'
$utf8 = New-Object System.Text.UTF8Encoding $false
[Console]::OutputEncoding = $utf8
$root = "$(git -C $PSScriptRoot rev-parse --show-toplevel)".Trim()

function Invoke-Git {
    # Git writes notes to the error stream, which must not end the script.
    $ErrorActionPreference = 'Continue'
    $output = & git -C $root @args 2>$null
    if ($LASTEXITCODE -ne 0) { throw "git $($args[0]) exited with $LASTEXITCODE" }
    return $output
}

function Format-Utc([datetime] $Time) {
    return $Time.ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ', [Globalization.CultureInfo]::InvariantCulture)
}

function Get-Lanes([string] $Stamp) {
    $number = 0
    $merged = @(Invoke-Git ls-tree -r --name-only origin/master Tasks/Done/ | ForEach-Object { if ($_ -match '/(BL-\d+)-[^/]+$') { $Matches[1] } })
    foreach ($branch in @(Invoke-Git for-each-ref '--format=%(refname:short)' 'refs/remotes/origin/BL-*')) {
        if ($branch -notmatch '^origin/(BL-\d+)-') { continue }
        $id = $Matches[1]
        if ($merged -contains $id) { continue }
        $path = @(Invoke-Git ls-tree --name-only $branch Tasks/Doing/ Tasks/Done/ | Where-Object { $_ -match "/$id-[^/]+\.md$" })[0]
        if (-not $path) { continue }
        $text = (Invoke-Git show "${branch}:$path") -join "`n"
        $title = if ($text -match '(?m)^title:\s*(.+)$') { $Matches[1].Trim() } else { $id }
        $claimed = "$(Invoke-Git log -1 --no-renames --diff-filter=A --format=%cI $branch -- "Tasks/Doing/$id-*")".Trim()
        $number++
        [pscustomobject][ordered]@{
            lane = $number
            task = $id
            title = $title
            phase = 'working'
            step = $(if ($path -like 'Tasks/Done/*') { "waiting for GitHub's checks" } else { 'working on it' })
            taskStartedAt = $(if ($claimed) { Format-Utc ([DateTimeOffset]::Parse($claimed, [Globalization.CultureInfo]::InvariantCulture)).UtcDateTime } else { $Stamp })
            heartbeatAt = $Stamp
        }
    }
}

function Publish-Status([bool] $HasEnded) {
    $stamp = Format-Utc (Get-Date)
    $lanes = @()
    if (-not $HasEnded) {
        Invoke-Git fetch --quiet --prune origin '+refs/heads/*:refs/remotes/origin/*' | Out-Null
        $lanes = @(Get-Lanes $stamp)
    }

    $json = [pscustomobject][ordered]@{
        schema = 1
        state = $(if ($lanes.Count -gt 0) { 'running' } else { 'ended' })
        publishedAt = $stamp
        lanes = $lanes
    } | ConvertTo-Json -Depth 4

    # An index of its own, so that the checkout's index and files never change.
    $file = Join-Path ([IO.Path]::GetTempPath()) "ScOWL-Nest-status-$PID.json"
    $env:GIT_INDEX_FILE = "$file.index"
    try {
        [IO.File]::WriteAllText($file, "$json`n", $utf8)
        $blob = "$(Invoke-Git hash-object -w --no-filters -- $file)".Trim()
        Invoke-Git read-tree --empty | Out-Null
        Invoke-Git update-index --add --cacheinfo "100644,$blob,status.json" | Out-Null
        $tree = "$(Invoke-Git write-tree)".Trim()
    }
    finally {
        [IO.File]::Delete($file)
        [IO.File]::Delete($env:GIT_INDEX_FILE)
        Remove-Item Env:GIT_INDEX_FILE
    }

    $commit = "$(Invoke-Git commit-tree $tree -m "Status at $stamp")".Trim()
    Invoke-Git push --quiet --force origin "${commit}:refs/heads/board" | Out-Null
    return "status: $($lanes.Count) task(s) published at $stamp"
}

if (-not $Watch) { Publish-Status $End.IsPresent; return }

$until = (Get-Date).AddMinutes($ForMinutes)
while ((Get-Date) -lt $until) {
    try { Publish-Status $false | Out-Null } catch { "status: not published, trying again in $EveryMinutes minutes: $_" }
    Start-Sleep -Seconds (60 * $EveryMinutes)
}
Publish-Status $true | Out-Null
"status: the watch ended after $ForMinutes minutes. Start it again if work goes on."
