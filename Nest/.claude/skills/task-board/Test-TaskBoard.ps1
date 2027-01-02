# Tests task-board.ps1 on a board of its own in the temporary folder. Runs in Windows PowerShell 5.1 and in pwsh.
$ErrorActionPreference = 'Stop'
$place = Join-Path ([IO.Path]::GetTempPath()) ('scowl-nest-board-' + [Guid]::NewGuid().ToString('N'))
$skill = Join-Path $place '.claude/skills/task-board'
$tasks = Join-Path $place 'Tasks'
New-Item -ItemType Directory -Force $skill | Out-Null
foreach ($state in 'Backlog', 'Doing', 'Blocked', 'Deferred', 'Done') { New-Item -ItemType Directory -Force (Join-Path $tasks $state) | Out-Null }
Copy-Item (Join-Path $PSScriptRoot 'task-board.ps1'), (Join-Path $PSScriptRoot 'TASK-TEMPLATE.md') $skill
$board = Join-Path $skill 'task-board.ps1'
$script:passed = 0

function Assert-Match([string] $What, $Actual, [string] $Pattern) {
    if ("$Actual" -notmatch $Pattern) { throw "$What`: expected something like '$Pattern', got '$Actual'." }
    $script:passed++
}
function Assert-Refused([string] $What, [string] $Pattern, [scriptblock] $Action) {
    $message = ''
    try { & $Action | Out-Null } catch { $message = $_.Exception.Message }
    Assert-Match $What $message $Pattern
}
function Edit-Task([string] $Id, [string] $From, [string] $To) {
    $file = Get-ChildItem $tasks -Recurse -Filter "$Id-*.md"
    $text = [IO.File]::ReadAllText($file.FullName)
    if (-not $text.Contains($From)) { throw "$Id does not contain '$From'." }
    [IO.File]::WriteAllText($file.FullName, $text.Replace($From, $To))
}
function Complete-Template([string] $Id) {
    $file = Get-ChildItem $tasks -Recurse -Filter "$Id-*.md"
    [IO.File]::WriteAllText($file.FullName, [regex]::Replace([IO.File]::ReadAllText($file.FullName), '<!--.*?-->', 'Something.'))
}

try {
    [IO.File]::WriteAllText((Join-Path $tasks 'SharedListFiles.txt'), "# lists`nLists/*.txt`n")
    Assert-Match 'the first ID' (& $board new -Title 'First: a task' -Touches 'Query,Lists/a.txt') '^BL-001  Tasks/Backlog/BL-001-first-a-task\.md$'
    & $board new -Title 'Second' -DependsOn BL-001 -Touches Rdf | Out-Null
    & $board new -Title 'Third' -Touches Query/Parser.cs -Priority High | Out-Null
    & $board new -Title 'Fourth' -Touches 'Mapping,Lists/a.txt' | Out-Null
    & $board new -Title 'Fifth' -Assignee Stewart | Out-Null
    Assert-Refused 'a dependency that does not exist' 'not on the board' { & $board new -Title 'X' -DependsOn BL-099 }

    Assert-Refused 'the comments of the template' 'comment of the template' { & $board check }
    foreach ($n in 1..5) { Complete-Template "BL-00$n" }
    Assert-Match 'a right board' (& $board check) '5 task'

    Assert-Match 'the highest priority goes first' (& $board next) '^BL-003'
    Assert-Match 'a skipped task' (& $board next -Skip BL-003) '^BL-001'
    Assert-Match 'BL-001 overlaps BL-003, but a shared list is no overlap' (& $board capacity) '^Capacity 2: .*BL-003, BL-004'

    Assert-Refused 'a task that waits' 'waiting on BL-001' { & $board move -Id BL-002 -To Doing }
    Assert-Refused 'a task for Stewart' 'assigned to Stewart' { & $board move -Id BL-005 -To Doing }
    Assert-Refused 'a move that is not allowed' 'cannot move from Backlog to Done' { & $board move -Id BL-001 -To Done -Reason 'x' }
    & $board move -Id BL-001 -To Doing | Out-Null
    Assert-Match 'nothing that overlaps a task in Doing' (& $board next) '^BL-004'
    Assert-Refused 'an open criterion' 'unticked' { & $board move -Id BL-001 -To Done -Reason 'x' }
    Edit-Task BL-001 '- [ ] Something.' '- [x] Something else.'
    Assert-Refused 'a reworded criterion' 'differ from when it was claimed' { & $board move -Id BL-001 -To Done -Reason 'x' }
    Edit-Task BL-001 '- [x] Something else.' '- [x] Something.'
    Assert-Refused 'no reason' 'needs -Reason' { & $board move -Id BL-001 -To Done }
    & $board move -Id BL-001 -To Done -Reason 'It works.' | Out-Null
    Assert-Match 'the finished task' ([IO.File]::ReadAllText((Get-ChildItem (Join-Path $tasks 'Done') -Filter 'BL-001*').FullName)) '(?s)completed: \d{4}-\d\d-\d\d.*Doing -> Done\. It works\.'
    Assert-Match 'a dependency that is done' (& $board status | Out-String) 'BL-002 .*\[ready'
    Assert-Refused 'Done is final' 'Done is final' { & $board move -Id BL-001 -To Backlog -Reason 'x' }

    Assert-Match 'the archive' (& $board archive -OlderThanDays 0) 'Archived 1 task'
    Assert-Refused 'an archived task' 'is archived' { & $board move -Id BL-001 -To Backlog -Reason 'x' }
    Assert-Match 'the archive counts for new IDs and dependencies' (& $board status | Out-String) '(?s)BL-002 .*\[ready.*Next free ID: BL-006'

    # Two branches that both took the next ID.
    & git -C $place init -q
    & git -C $place -c core.autocrlf=false add . 2>$null
    & git -C $place -c user.name=test -c user.email=test@example.com commit -q -m base
    $second = Get-ChildItem $tasks -Recurse -Filter 'BL-002-*.md'
    [IO.File]::WriteAllText((Join-Path $tasks 'Backlog/BL-002-mine.md'), [IO.File]::ReadAllText($second.FullName).Replace('Second', 'Mine'))
    Assert-Refused 'one ID for two tasks' 'Run dedupe' { & $board check }
    Assert-Match 'the new task gets another ID' (& $board dedupe -Since HEAD 3>$null | Out-String) '^BL-002 -> BL-006  Mine'
    Assert-Match 'the board after dedupe' (& $board check) '6 task'
    Write-Output "task-board.ps1: $script:passed checks passed."
}
finally {
    Remove-Item -LiteralPath $place -Recurse -Force
}
