<#
.SYNOPSIS
    Operates the ScOWL-Nest task board: each task is one Markdown file under Tasks, and the
    folder it is in is its status.

.DESCRIPTION
    People and AI agents number, move and archive tasks with this script, so that it
    happens the same way every time. It comes from Snip's board, without the parts for
    lanes and audits that ScOWL-Nest does not have.

      status    The whole board. Each Backlog task is marked ready, waiting, or needing Stewart.
      next      The task to take next.
      capacity  How many tasks could be in progress at once.
      next-id   The next free task ID.
      new       Creates a task in Backlog from TASK-TEMPLATE.md.
      move      Moves a task to another state and adds a Log line.
      archive   Moves finished tasks into Done/<yyyy-MM-dd>/.
      dedupe    Renumbers new tasks whose ID another branch took first.
      check     Finds mistakes on the board. GitHub runs it for every pull request.

    Keep this file ASCII only: Windows PowerShell 5.1 reads it in the system's code page.
    It runs in Windows PowerShell 5.1, and with pwsh on Windows, Linux and macOS.

.EXAMPLE
    pwsh .claude/skills/task-board/task-board.ps1 new -Title "Read OWL/XML files" -Touches Formats/OwlXml

.EXAMPLE
    pwsh .claude/skills/task-board/task-board.ps1 move -Id BL-014 -To Blocked -Reason "Needs a decision by Stewart."
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateSet('status', 'next', 'capacity', 'next-id', 'new', 'move', 'archive', 'dedupe', 'check')]
    [string] $Command,

    [string] $Id,

    [ValidateSet('Backlog', 'Doing', 'Blocked', 'Deferred', 'Done')]
    [string] $To,

    [string] $Reason,

    [string] $Title,

    [ValidateSet('High', 'Normal', 'Low')]
    [string] $Priority = 'Normal',

    [ValidateSet('Claude', 'Stewart')]
    [string] $Assignee = 'Claude',

    [string[]] $DependsOn = @(),

    # Folders or files the task will change. '*' or nothing means it may change anything,
    # so it never runs beside another task.
    [string[]] $Touches = @(),

    # Task IDs 'next' must not offer.
    [string[]] $Skip = @(),

    # For 'dedupe': the git ref whose task files keep their IDs.
    [string] $Since = 'origin/master',

    # For 'archive': only tasks completed at least this many days ago.
    [ValidateRange(0, 3650)]
    [int] $OlderThanDays = 7,

    # For 'archive': all of Done, but only once it holds more than $DoneListLimit tasks.
    [switch] $WhenDoneIsLong
)

$ErrorActionPreference = 'Stop'

$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
# The checkout this script is in, so that an agent in a worktree of its own moves its own copy.
$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$Board = [IO.Path]::GetFullPath((Join-Path $RepoRoot 'Tasks'))
$DoneFolder = Join-Path $Board 'Done'
# The most finished tasks Done may hold before 'archive -WhenDoneIsLong' clears it:
# few enough that Stewart can read Done in 'status' at a glance.
$DoneListLimit = 20
$Template = Join-Path $PSScriptRoot 'TASK-TEMPLATE.md'
$States = @('Backlog', 'Doing', 'Blocked', 'Deferred', 'Done')
$Today = (Get-Date).ToString('yyyy-MM-dd')
$PriorityRank = @{ 'High' = 0; 'Normal' = 1; 'Low' = 2 }
$AllowedMoves = @{
    'Backlog'  = @('Doing', 'Blocked', 'Deferred')
    'Doing'    = @('Done', 'Blocked', 'Deferred', 'Backlog')
    'Blocked'  = @('Backlog', 'Doing', 'Deferred')
    'Deferred' = @('Backlog')
    'Done'     = @()
}

if (-not (Test-Path -LiteralPath $Board)) { throw "Task board not found at $Board." }

function Read-Text([string] $Path) { return [IO.File]::ReadAllText($Path, $Utf8NoBom) }

function Write-Text([string] $Path, [string] $Text) { [IO.File]::WriteAllText($Path, $Text, $Utf8NoBom) }

function ConvertTo-Task([IO.FileInfo] $File) {
    $text = Read-Text $File.FullName
    $fields = @{}
    $header = [regex]::Match($text, '(?s)\A\s*---\r?\n(.*?)\r?\n---')
    if ($header.Success) {
        foreach ($line in ($header.Groups[1].Value -split '\r?\n')) {
            $pair = [regex]::Match($line, '^([A-Za-z][A-Za-z-]*):\s*(.*)$')
            if ($pair.Success) { $fields[$pair.Groups[1].Value] = $pair.Groups[2].Value.Trim() }
        }
    }

    $relative = $File.FullName.Substring($Board.Length).TrimStart('\', '/')
    $state = ($relative -split '[\\/]')[0]

    $taskId = [string]$fields['id']
    if (-not $taskId) { $taskId = [regex]::Match($File.Name, '^BL-\d+').Value }

    $dependencies = @()
    if ($fields['depends-on']) {
        $dependencies = @([regex]::Matches($fields['depends-on'], 'BL-\d+') | ForEach-Object { $_.Value })
    }

    $touched = @()
    if ($fields['touches']) {
        $touched = @(($fields['touches'].Trim('[', ']', ' ') -split ',') |
            ForEach-Object { ConvertTo-TouchPath $_ } | Where-Object { $_ })
    }
    if ($touched.Count -eq 0) { $touched = @('*') }

    $taskPriority = [string]$fields['priority']
    if (-not $PriorityRank.ContainsKey($taskPriority)) { $taskPriority = 'Normal' }

    return [pscustomobject]@{
        Id        = $taskId
        Number    = [int]($taskId -replace '\D', '')
        Title     = [string]$fields['title']
        Priority  = $taskPriority
        Assignee  = [string]$fields['assignee']
        DependsOn = $dependencies
        Touches   = $touched
        Completed = [string]$fields['completed']
        State     = $state
        Archived  = ($state -eq 'Done') -and ($File.DirectoryName -ne $DoneFolder)
        Path      = $File.FullName
        Relative  = 'Tasks/' + $relative.Replace([string][char]92, '/')
    }
}

function ConvertTo-TouchPath([string] $Item) {
    return $Item.Trim().Trim('"', "'").Replace([string][char]92, '/').TrimEnd('/')
}

# Lists many tasks add lines to at once: every path in Tasks/SharedListFiles.txt, one a line,
# with '*' for any characters except '/'. Each is marked merge=union in .gitattributes, so two
# tasks that both add a line never conflict, and naming one in touches makes no overlap.
$script:SharedListPatterns = $null

function Get-SharedListPatterns {
    if ($null -ne $script:SharedListPatterns) { return $script:SharedListPatterns }
    $entries = @()
    $listFile = Join-Path $Board 'SharedListFiles.txt'
    if (Test-Path -LiteralPath $listFile) {
        foreach ($line in [IO.File]::ReadAllLines($listFile)) {
            $entry = $line.Trim()
            if ($entry -ne '' -and -not $entry.StartsWith('#')) { $entries += $entry }
        }
    }
    $script:SharedListPatterns = @($entries | ForEach-Object {
            $regex = '^' + ([regex]::Escape($_) -replace '\\\*', '[^/]*') + '$'
            [regex]::new($regex, [Text.RegularExpressions.RegexOptions]::IgnoreCase)
        })
    return $script:SharedListPatterns
}

function Test-SharedListFile([string] $Path) {
    foreach ($pattern in (Get-SharedListPatterns)) { if ($pattern.IsMatch($Path)) { return $true } }
    return $false
}

# True when path -X is equal to or inside path -Y, or -Y inside -X.
function Test-PathNesting([string] $X, [string] $Y) {
    if ($X -ieq $Y) { return $true }
    if ($X.StartsWith("$Y/", [StringComparison]::OrdinalIgnoreCase)) { return $true }
    return $Y.StartsWith("$X/", [StringComparison]::OrdinalIgnoreCase)
}

# Two tasks overlap when either may touch anything, or one names a path equal to or
# inside a path the other names. A shared list file overlaps nothing, not even the folder it is in.
function Test-Overlap([string[]] $A, [string[]] $B) {
    if ($A -contains '*' -or $B -contains '*') { return $true }
    foreach ($x in $A) {
        if (Test-SharedListFile $x) { continue }
        foreach ($y in $B) {
            if (Test-SharedListFile $y) { continue }
            if (Test-PathNesting $x $y) { return $true }
        }
    }
    return $false
}

function Get-Tasks {
    $files = @(Get-ChildItem -Path $Board -Recurse -File -Filter 'BL-*.md')
    $tasks = @($files | ForEach-Object { ConvertTo-Task $_ } | Where-Object { $States -contains $_.State })
    # Archived tasks that share an ID are history and never change, so only a pair with a live
    # task in it is warned about; 'dedupe' renumbers that live task.
    foreach ($duplicate in @($tasks | Group-Object Id | Where-Object { $_.Count -gt 1 -and @($_.Group | Where-Object { -not $_.Archived }).Count -gt 0 })) {
        $where = ($duplicate.Group | ForEach-Object { $_.Relative }) -join ', '
        Write-Warning "Duplicate task ID $($duplicate.Name): $where"
    }
    return , $tasks
}

function Find-Task([object[]] $Tasks, [string] $TaskId) {
    if (-not $TaskId) { throw 'Name the task with -Id, for example -Id BL-007.' }
    $wanted = $TaskId.Trim().ToUpperInvariant()
    $live = @($Tasks | Where-Object { $_.Id -eq $wanted -and -not $_.Archived })
    if ($live.Count -gt 1) {
        # Acting on the first match would move the wrong task. Two branches can file the
        # same ID; 'dedupe' renumbers the later one.
        $where = ($live | ForEach-Object { $_.Relative }) -join ', '
        throw "$wanted names $($live.Count) tasks ($where). Renumber the duplicates with the 'dedupe' command first."
    }
    if ($live.Count -gt 0) { return $live[0] }
    if (@($Tasks | Where-Object { $_.Id -eq $wanted }).Count -gt 0) {
        throw "$wanted is archived. Archived tasks are never changed; file a new task instead."
    }
    throw "There is no task $wanted on the board."
}

function Get-DoneIds([object[]] $Tasks) {
    return @($Tasks | Where-Object { $_.State -eq 'Done' } | ForEach-Object { $_.Id })
}

function Get-MissingDependencies($Task, [object[]] $DoneIds) {
    return @($Task.DependsOn | Where-Object { $DoneIds -notcontains $_ })
}

# How many unfinished tasks wait on this one, directly or through others. Ready tasks
# with more waiting on them go first, so the work that unlocks the most parallel work
# lands first.
function Get-WaitingCounts([object[]] $Tasks) {
    $open = @($Tasks | Where-Object { $_.State -ne 'Done' })
    $dependents = @{}
    foreach ($task in $open) {
        foreach ($dependency in $task.DependsOn) {
            if (-not $dependents.ContainsKey($dependency)) { $dependents[$dependency] = @() }
            $dependents[$dependency] += $task.Id
        }
    }
    $counts = @{}
    foreach ($task in $open) {
        $seen = @{}
        $queue = New-Object System.Collections.Queue
        $queue.Enqueue($task.Id)
        while ($queue.Count -gt 0) {
            $current = $queue.Dequeue()
            foreach ($waiter in @($dependents[$current])) {
                if ($waiter -and -not $seen.ContainsKey($waiter)) { $seen[$waiter] = $true; $queue.Enqueue($waiter) }
            }
        }
        $counts[$task.Id] = $seen.Count
    }
    return $counts
}

# How many whole areas, such as Query, a task's touches name. '*' counts as more than any
# list. Of two otherwise equal ready tasks the narrower goes first.
function Get-TouchBreadth($Task) {
    if ($Task.Touches -contains '*') { return [int]::MaxValue }
    return @($Task.Touches | Where-Object { -not (Test-SharedListFile $_) -and -not $_.Contains('/') }).Count
}

function Get-ReadyTasks([object[]] $Tasks) {
    $doneIds = Get-DoneIds $Tasks
    $waiting = Get-WaitingCounts $Tasks
    $ready = @($Tasks | Where-Object {
            $_.State -eq 'Backlog' -and
            $_.Assignee -eq 'Claude' -and
            @(Get-MissingDependencies $_ $doneIds).Count -eq 0
        })
    return , @($ready | Sort-Object -Property @{ Expression = { $PriorityRank[$_.Priority] } },
        @{ Expression = { $waiting[$_.Id] }; Descending = $true },
        @{ Expression = { Get-TouchBreadth $_ } }, Number)
}

# The Doing task a ready task would collide with, or $null if it can start now.
function Get-Collision($Task, [object[]] $Tasks) {
    foreach ($busy in @($Tasks | Where-Object { $_.State -eq 'Doing' })) {
        if (Test-Overlap $Task.Touches $busy.Touches) { return $busy }
    }
    return $null
}

# The ready tasks, in 'next' order, each marked with why it can or cannot start now. A task
# that overlaps one in Doing waits, and holds back the later tasks that overlap it, so that
# small tasks do not keep a large one from ever starting.
function Get-StartOrder([object[]] $Ready, [object[]] $Tasks) {
    $reserved = @()
    foreach ($task in $Ready) {
        $busy = Get-Collision $task $Tasks
        if ($busy) {
            $reserved += $task
            [pscustomobject]@{ Task = $task; Start = $false; Behind = $busy; HeldBy = $null }
            continue
        }
        $holder = @($reserved | Where-Object { Test-Overlap $task.Touches $_.Touches }) | Select-Object -First 1
        [pscustomobject]@{ Task = $task; Start = (-not $holder); Behind = $null; HeldBy = $holder }
    }
}

function Get-NextId([object[]] $Tasks) {
    $highest = 0
    foreach ($task in $Tasks) { if ($task.Number -gt $highest) { $highest = $task.Number } }
    return 'BL-{0:D3}' -f ($highest + 1)
}

function Set-FrontMatterField([string] $Text, [string] $Name, [string] $Value) {
    $pattern = [regex]::new("(?m)^$([regex]::Escape($Name)):[^\r\n]*")
    if ($pattern.IsMatch($Text)) { return $pattern.Replace($Text, "${Name}: $Value", 1) }
    $closing = [regex]::new('(?s)\A(\s*---\r?\n.*?)(\r?\n---)')
    return $closing.Replace($Text, "`$1`n${Name}: $Value`$2", 1)
}

function Add-LogLine([string] $Text, [string] $Line) {
    if ($Text.Contains("`r`n")) { $newline = "`r`n" } else { $newline = "`n" }
    $body = $Text.TrimEnd()
    if (-not [regex]::IsMatch($body, '(?m)^## Log\s*$')) { $body += "$newline$newline## Log$newline" }
    return "$body$newline$Line$newline"
}

# The acceptance criteria as they read with every box unticked, one string per criterion
# (a "- [ ]" or "- [x]" line with its indented continuation lines), whitespace collapsed,
# so ticking a box or rewrapping a line changes nothing and rewording one does.
function Get-AcceptanceCriteria([string] $Text) {
    $section = [regex]::Match($Text, '(?ms)^## Acceptance criteria[ \t]*\r?$(.*?)(?=^## |\z)')
    if (-not $section.Success) { return @() }
    $criteria = New-Object System.Collections.Generic.List[string]
    foreach ($line in ($section.Groups[1].Value -split '\r?\n')) {
        if ($line -match '^\s*[-*] \[[ xX]\]\s*(.*)$') { $criteria.Add($Matches[1]); continue }
        if ($criteria.Count -gt 0 -and $line -match '^\s+\S') { $criteria[$criteria.Count - 1] += ' ' + $line.Trim() }
    }
    return @($criteria | ForEach-Object { ($_ -replace '\s+', ' ').Trim() })
}

# The first 8 hex digits of a criterion's SHA-256: short enough for a Log line, long
# enough that a reworded criterion never matches by chance.
function Get-CriterionFingerprint([string] $Criterion) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $hash = $sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($Criterion)) } finally { $sha.Dispose() }
    return (-join ($hash[0..3] | ForEach-Object { $_.ToString('x2') }))
}

# The " Criteria at claim: <fingerprints>." text a claim adds to its Log line, or '' when
# the task has no acceptance criteria.
function Get-ClaimSnapshot([string] $Text) {
    $prints = @(Get-AcceptanceCriteria $Text | ForEach-Object { Get-CriterionFingerprint $_ })
    if ($prints.Count -eq 0) { return '' }
    return " Criteria at claim: $($prints -join ' ')."
}

# Throws, naming each criterion added or reworded and counting those removed, when the
# criteria differ from the latest claim's snapshot. A task claimed before snapshots
# existed has none and is not checked.
function Assert-CriteriaUnchangedSinceClaim($Task, [string] $Text) {
    $claims = [regex]::Matches($Text, '(?m)^\s*-\s.*-> Doing\..*Criteria at claim: ([0-9a-f ]+)\.')
    if ($claims.Count -eq 0) { return }
    $atClaim = @($claims[$claims.Count - 1].Groups[1].Value -split ' ' | Where-Object { $_ })
    $now = @(Get-AcceptanceCriteria $Text)
    $nowPrints = @($now | ForEach-Object { Get-CriterionFingerprint $_ })
    $changed = @(for ($i = 0; $i -lt $now.Count; $i++) { if ($atClaim -notcontains $nowPrints[$i]) { $now[$i] } })
    $removed = @($atClaim | Where-Object { $nowPrints -notcontains $_ }).Count
    if ($changed.Count -eq 0 -and $removed -eq 0) { return }
    $lines = @($changed | ForEach-Object { "  changed or added: $_" })
    if ($removed -gt 0) { $lines += "  removed: $removed criteria" }
    throw ("$($Task.Id)'s acceptance criteria differ from when it was claimed:`n" + ($lines -join "`n") +
        "`nA run meets its criteria as written. If one cannot be met, move the task to Blocked and say why; " +
        "to change criteria, move it to Backlog, edit them there, and claim it again.")
}

switch ($Command) {

    'status' {
        $tasks = Get-Tasks
        $doneIds = Get-DoneIds $tasks
        $readyIds = @((Get-ReadyTasks $tasks) | ForEach-Object { $_.Id })
        $heldBy = @{}
        foreach ($entry in @(Get-StartOrder (Get-ReadyTasks $tasks) $tasks)) {
            if ($entry.HeldBy) { $heldBy[$entry.Task.Id] = $entry.HeldBy.Id }
        }

        foreach ($state in $States) {
            $inState = @($tasks | Where-Object { $_.State -eq $state -and -not $_.Archived } | Sort-Object Number)
            Write-Output ('{0} ({1})' -f $state, $inState.Count)
            foreach ($task in $inState) {
                $flag = ''
                if ($state -eq 'Backlog') {
                    $missing = @(Get-MissingDependencies $task $doneIds)
                    if ($task.Assignee -ne 'Claude') { $flag = "needs $($task.Assignee)" }
                    elseif ($missing.Count -gt 0) { $flag = 'waiting on ' + ($missing -join ', ') }
                    else {
                        $flag = 'ready, #' + ([array]::IndexOf($readyIds, $task.Id) + 1) + ' in queue'
                        $collision = Get-Collision $task $tasks
                        if ($collision) { $flag += ", overlaps $($collision.Id) in Doing" }
                        elseif ($heldBy.ContainsKey($task.Id)) { $flag += ", held back behind $($heldBy[$task.Id])" }
                    }
                }
                elseif ($state -eq 'Done' -and $task.Completed) { $flag = "completed $($task.Completed)" }

                $line = '  {0,-7} {1,-6} {2,-7} {3}' -f $task.Id, $task.Priority, $task.Assignee, $task.Title
                if ($flag) { $line += "  [$flag]" }
                Write-Output $line
            }
        }

        $archived = @($tasks | Where-Object { $_.Archived })
        $folders = @($archived | ForEach-Object { Split-Path (Split-Path $_.Path -Parent) -Leaf } | Sort-Object -Unique)
        Write-Output ('Done archive: {0} task(s) in {1} folder(s)' -f $archived.Count, $folders.Count)
        Write-Output ('Next free ID: {0}' -f (Get-NextId $tasks))
    }

    'next' {
        $tasks = Get-Tasks
        $skipIds = @($Skip | ForEach-Object { $_ -split '[,\s]+' } | Where-Object { $_ } | ForEach-Object { $_.ToUpperInvariant() })
        $ready = @((Get-ReadyTasks $tasks) | Where-Object { $skipIds -notcontains $_.Id })
        if ($ready.Count -eq 0) { Write-Output 'No task is ready.'; break }
        $order = @(Get-StartOrder $ready $tasks)
        $free = @($order | Where-Object { $_.Start } | ForEach-Object { $_.Task })
        if ($free.Count -eq 0) {
            $first = $order[0]
            $held = @($order | Where-Object { $_.HeldBy }).Count
            $also = if ($held) { "; $held more held back behind the tasks waiting" } else { '' }
            Write-Output ('No task can start yet: every ready task overlaps one in Doing or waits behind one that does, e.g. {0} with {1}{2}.' -f $first.Task.Id, $first.Behind.Id, $also)
            break
        }
        $task = $free[0]
        Write-Output ('{0}  {1}' -f $task.Id, $task.Relative)
    }

    'capacity' {
        # Greedy in 'next' order: a ready task is picked when 'next' would let it start
        # (Get-StartOrder: it overlaps no Doing task and is not held back behind a waiting
        # one) and its touches overlap no task picked before it.
        $tasks = Get-Tasks
        $doing = @($tasks | Where-Object { $_.State -eq 'Doing' })
        $claimed = @()
        $picked = @()
        foreach ($entry in @(Get-StartOrder (Get-ReadyTasks $tasks) $tasks)) {
            if (-not $entry.Start) { continue }
            $overlaps = $false
            foreach ($touches in $claimed) {
                if (Test-Overlap $entry.Task.Touches $touches) { $overlaps = $true; break }
            }
            if ($overlaps) { continue }
            $picked += $entry.Task.Id
            $claimed += , $entry.Task.Touches
        }
        if ($picked.Count -eq 0) { $more = 'none more can start' }
        else { $more = '{0} more can start ({1})' -f $picked.Count, ($picked -join ', ') }
        Write-Output ('Capacity {0}: {1} in Doing, {2}.' -f ($doing.Count + $picked.Count), $doing.Count, $more)
    }

    'next-id' {
        Write-Output (Get-NextId (Get-Tasks))
    }

    'new' {
        if (-not $Title) { throw 'Give the task a title with -Title.' }
        $tasks = Get-Tasks
        $newId = Get-NextId $tasks

        # powershell -File passes "BL-001,BL-002" as one string, so split it here.
        $dependencies = @($DependsOn | ForEach-Object { $_ -split '[,\s]+' } | Where-Object { $_ } |
            ForEach-Object { $_.ToUpperInvariant() })
        foreach ($dependency in $dependencies) {
            if ($dependency -notmatch '^BL-\d+$') { throw "'$dependency' is not a task ID." }
            if (@($tasks | Where-Object { $_.Id -eq $dependency }).Count -eq 0) {
                throw "Dependency $dependency is not on the board."
            }
        }

        $touchList = @($Touches | ForEach-Object { $_ -split ',' } | ForEach-Object { ConvertTo-TouchPath $_ } | Where-Object { $_ })
        $slug = ($Title.ToLowerInvariant() -replace '[^a-z0-9]+', '-').Trim('-')
        if ($slug.Length -gt 60) { $slug = $slug.Substring(0, 60).TrimEnd('-') }
        $fileName = "$newId-$slug.md"
        $path = Join-Path (Join-Path $Board 'Backlog') $fileName
        if (Test-Path -LiteralPath $path) { throw "$path already exists." }

        $text = (Read-Text $Template).
            Replace('{{ID}}', $newId).
            Replace('{{TITLE}}', $Title.Trim()).
            Replace('{{PRIORITY}}', $Priority).
            Replace('{{ASSIGNEE}}', $Assignee).
            Replace('{{DEPENDS}}', ($dependencies -join ', ')).
            Replace('{{TOUCHES}}', ($touchList -join ', ')).
            Replace('{{DATE}}', $Today)
        Write-Text $path $text
        Write-Output "$newId  Tasks/Backlog/$fileName"
    }

    'move' {
        if (-not $To) { throw 'Give the destination state with -To.' }
        $tasks = Get-Tasks
        $task = Find-Task $tasks $Id
        $from = $task.State

        if ($from -eq $To) { throw "$($task.Id) is already in $To." }
        if ($AllowedMoves[$from] -notcontains $To) {
            $allowed = $AllowedMoves[$from] -join ', '
            if (-not $allowed) { $allowed = 'nothing; Done is final' }
            throw "$($task.Id) cannot move from $from to $To. From $from it may move to: $allowed."
        }
        if ($To -ne 'Doing' -and -not $Reason) {
            throw "Moving to $To needs -Reason: a completion note for Done, the blocker and who can clear it for Blocked, why and when to revisit for Deferred."
        }
        if ($To -eq 'Doing') {
            if ($task.Assignee -ne 'Claude') { throw "$($task.Id) is assigned to $($task.Assignee); Claude does not claim it." }
            $missing = @(Get-MissingDependencies $task (Get-DoneIds $tasks))
            if ($missing.Count -gt 0) { throw "$($task.Id) is waiting on $($missing -join ', ')." }
        }

        $text = Read-Text $task.Path
        if ($To -eq 'Done') {
            if ([regex]::IsMatch($text, '(?m)^\s*[-*] \[ \]')) {
                throw "$($task.Id) still has unticked acceptance criteria. Tick them, or move it to Blocked and say why."
            }
            Assert-CriteriaUnchangedSinceClaim $task $text
            $text = Set-FrontMatterField $text 'completed' $Today
        }

        $line = "- ${Today}: $from -> $To."
        if ($Reason) { $line += ' ' + $Reason.Trim() }
        if ($To -eq 'Doing') { $line += Get-ClaimSnapshot $text }
        $text = Add-LogLine $text $line

        $fileName = Split-Path $task.Path -Leaf
        $destination = Join-Path (Join-Path $Board $To) $fileName
        if (Test-Path -LiteralPath $destination) { throw "$destination already exists." }

        Write-Text $task.Path $text
        Move-Item -LiteralPath $task.Path -Destination $destination
        Write-Output "$($task.Id)  $from -> $To  Tasks/$To/$fileName"
    }

    'dedupe' {
        # git reports "not in <ref>" on stderr, which is the answer here, not a failure;
        # under 'Stop' Windows PowerShell would turn it into a terminating error.
        $ErrorActionPreference = 'Continue'
        $tasks = Get-Tasks
        $changed = @(& git -C $RepoRoot diff --name-only "$Since" -- '*.md' 2>$null | Where-Object { $_ } |
            ForEach-Object { [IO.Path]::GetFullPath((Join-Path $RepoRoot $_)) } | Where-Object { Test-Path -LiteralPath $_ })
        $renamed = 0
        # A group counts when it holds a live task: another session can archive its Done copy of
        # an ID while this one files a new task with it. An archived task never changes, so
        # every live task beside an archived one is renumbered.
        foreach ($group in @($tasks | Group-Object Id | Where-Object { $_.Count -gt 1 -and @($_.Group | Where-Object { -not $_.Archived }).Count -gt 0 })) {
            $shared = @(); $mine = @()
            $archivedCopies = @($group.Group | Where-Object { $_.Archived })
            foreach ($task in @($group.Group | Where-Object { -not $_.Archived })) {
                if ($archivedCopies.Count -gt 0) { $mine += $task; continue }
                $relative = $task.Path.Substring($RepoRoot.Length).TrimStart('\', '/').Replace([string][char]92, '/')
                & git -C $RepoRoot cat-file -e "${Since}:$relative" 2>$null
                if ($LASTEXITCODE -eq 0) { $shared += $task } else { $mine += $task }
            }
            # With nothing shared (both new), the first keeps the ID.
            if ($shared.Count -eq 0 -and $archivedCopies.Count -eq 0) { $mine = @($mine | Select-Object -Skip 1) }
            $groupPaths = @($group.Group | ForEach-Object { [IO.Path]::GetFullPath($_.Path) })
            foreach ($task in $mine) {
                $old = $task.Id
                $new = Get-NextId (Get-Tasks)
                $text = Read-Text $task.Path
                $text = [regex]::Replace($text, "(?m)^id: $old\b", "id: $new")
                $text = [regex]::Replace($text, "(?m)^# $old\b", "# $new")
                Write-Text $task.Path $text
                $target = Join-Path (Split-Path $task.Path -Parent) ((Split-Path $task.Path -Leaf) -replace "^$old", $new)
                Move-Item -LiteralPath $task.Path -Destination $target
                # This branch's other changes that mention the old ID meant this task; the
                # group's other task files keep their own ID line.
                foreach ($file in $changed) {
                    if ($groupPaths -contains $file -or -not (Test-Path -LiteralPath $file)) { continue }
                    $body = Read-Text $file
                    $updated = [regex]::Replace($body, "\b$old\b", $new)
                    if ($updated -ne $body) { Write-Text $file $updated }
                }
                $changed = @($changed | ForEach-Object { if ($_ -eq [IO.Path]::GetFullPath($task.Path)) { [IO.Path]::GetFullPath($target) } else { $_ } })
                Write-Output "$old -> $new  $($task.Title)"
                $renamed++
            }
        }
        if ($renamed -eq 0) { Write-Output 'No duplicate IDs.' }
    }

    'archive' {
        $tasks = Get-Tasks
        $finished = @($tasks | Where-Object { $_.State -eq 'Done' -and -not $_.Archived })
        if ($WhenDoneIsLong) {
            if ($finished.Count -le $DoneListLimit) {
                Write-Output ('Done holds {0} task(s); it is archived once it holds more than {1}.' -f $finished.Count, $DoneListLimit)
                break
            }
            $OlderThanDays = 0
        }
        $cutoff = (Get-Date).Date.AddDays(-$OlderThanDays)
        $due = @()

        foreach ($task in $finished) {
            $completed = [datetime]::MinValue
            $parsed = [datetime]::TryParseExact($task.Completed, 'yyyy-MM-dd',
                [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::None, [ref]$completed)
            if (-not $parsed) {
                $completed = (Get-Item -LiteralPath $task.Path).LastWriteTime.Date
                Write-Warning ("{0} has no completed date; using its file date, {1}." -f $task.Id, $completed.ToString('yyyy-MM-dd'))
            }
            if ($completed -le $cutoff) { $due += $task }
        }

        if ($due.Count -eq 0) {
            Write-Output ('Nothing in Done was completed on or before {0}.' -f $cutoff.ToString('yyyy-MM-dd'))
            break
        }

        # One folder per day: a later archive the same day adds to it, so Done stays short.
        $stamp = (Get-Date).ToString('yyyy-MM-dd')
        $folder = Join-Path $DoneFolder $stamp
        New-Item -ItemType Directory -Path $folder -Force | Out-Null
        foreach ($task in $due) {
            Move-Item -LiteralPath $task.Path -Destination (Join-Path $folder (Split-Path $task.Path -Leaf))
        }
        $ids = ($due | Sort-Object Number | ForEach-Object { $_.Id }) -join ', '
        Write-Output ('Archived {0} task(s) to Tasks/Done/{1}: {2}' -f $due.Count, $stamp, $ids)
    }

    'check' {
        $tasks = Get-Tasks 3>$null
        $faults = @()
        foreach ($group in @($tasks | Group-Object Id | Where-Object { $_.Count -gt 1 })) {
            $faults += "$($group.Name) is the ID of $($group.Count) tasks. Run dedupe."
        }
        $ids = @($tasks | ForEach-Object { $_.Id })
        foreach ($task in $tasks) {
            $text = Read-Text $task.Path
            $name = Split-Path $task.Path -Leaf
            if ($task.Id -notmatch '^BL-\d{3,}$' -or -not $name.StartsWith("$($task.Id)-")) { $faults += "$($task.Relative): the file name and the id do not agree." }
            if (-not $task.Title) { $faults += "$($task.Relative): no title." }
            if (@('Claude', 'Stewart') -notcontains $task.Assignee) { $faults += "$($task.Relative): the assignee must be Claude or Stewart." }
            foreach ($dependency in $task.DependsOn) {
                if ($ids -notcontains $dependency) { $faults += "$($task.Relative): depends on $dependency, which does not exist." }
                if ($dependency -eq $task.Id) { $faults += "$($task.Relative): depends on itself." }
            }
            if ($text.Contains('<!--')) { $faults += "$($task.Relative): a comment of the template is still there." }
            if (@(Get-AcceptanceCriteria $text).Count -eq 0) { $faults += "$($task.Relative): no acceptance criteria." }
            if ($task.State -eq 'Done' -and (-not $task.Completed -or [regex]::IsMatch($text, '(?m)^\s*[-*] \[ \]'))) {
                $faults += "$($task.Relative): is in Done, but was not finished with 'move'."
            }
        }
        if ($faults.Count -gt 0) { throw ("The board has $($faults.Count) mistake(s):`n  " + ($faults -join "`n  ")) }
        Write-Output "The board is right: $($tasks.Count) task(s)."
    }
}
