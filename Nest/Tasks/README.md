# Task board

One Markdown file for each task. **The folder a file is in is its status.** The [live board](https://stewartscottrogers.github.io/ScOWL-Nest/board/) shows the same files as columns.

| Folder | Means | May move to |
|---|---|---|
| `Backlog/` | Waiting. Ready when it is assigned to Claude and everything it depends on is done | `Doing`, `Blocked`, `Deferred` |
| `Doing/` | Being worked on | `Done`, `Blocked`, `Deferred`, `Backlog` |
| `Blocked/` | Cannot go on. The last `Log` line says why, and who can change that | `Backlog`, `Doing`, `Deferred` |
| `Deferred/` | Not now. The last `Log` line says why | `Backlog` |
| `Done/` | Finished | Nowhere. More work is a new task |
| `Done/<yyyy-MM-dd>/` | The archive. Never edited | |

## In Claude Code

| Command | Does |
|---|---|
| `/task-plan <request>` | Splits a request into tasks in `Backlog`. Starts nothing |
| `/task-run [BL-###]` | Does the next ready task, or the one you name, up to a merged pull request |
| `/task-status` | Says what is ready, what waits, and what needs Stewart |
| `/task-archive [days]` | Moves finished tasks into the archive |

## By hand

Use the script. It checks the move, writes the `Log` line, and never gives two tasks one ID. On Windows without `pwsh`, write `powershell -ExecutionPolicy Bypass -File` instead.

```
pwsh .claude/skills/task-board/task-board.ps1 status
pwsh .claude/skills/task-board/task-board.ps1 new -Title "Add a CockroachDB engine" -Touches Engines/mysql
pwsh .claude/skills/task-board/task-board.ps1 move -Id BL-007 -To Deferred -Reason "Nobody has asked for it."
```

A task assigned to `Stewart` is a decision or an action that only Stewart can take. Claude never claims one.

`publish-status.ps1`, beside that script, tells the [factory tour](https://www.ohreallymedia.com/factory/) which tasks are being worked on. It writes `status.json` on the branch `board`.

All the rules are in [`.claude/skills/task-board/SKILL.md`](../.claude/skills/task-board/SKILL.md).
