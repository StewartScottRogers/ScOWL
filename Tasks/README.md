# Task board

One Markdown file for each task. **The folder a file is in is its status.** The [live board](https://stewartscottrogers.github.io/ScOWL-Wisdom/) shows the same files as columns, with the tabs Tasks, Audit and Gaps.

| Folder | Means | May move to |
|---|---|---|
| `Backlog/` | Waiting. Ready when it is assigned to Claude and everything it depends on is done | `Doing`, `Blocked`, `Deferred` |
| `Doing/` | Being worked on | `Done`, `Blocked`, `Deferred`, `Backlog` |
| `Blocked/` | Cannot go on. The last `Log` line says why, and who can change that | `Backlog`, `Doing`, `Deferred` |
| `Deferred/` | Not now. The last `Log` line says why | `Backlog` |
| `Done/` | Finished | Nowhere. More work is a new task |
| `Done/<yyyy-MM-dd>/` | The archive. Never edited | |

| Command in Claude Code | Does |
|---|---|
| `/task-plan <request>` | Splits a request into tasks in `Backlog`. Starts nothing |
| `/task-run [BL-###]` | Does the next ready task, or the one you name |
| `/task-status` | Says what is ready, what waits, and what needs Stewart |
| `/task-archive [days]` | Moves finished tasks into the archive |

By hand, use the script, never `git mv`: `pwsh .claude/skills/task-board/task-board.ps1 status`. All the rules are in [`.claude/skills/task-board/SKILL.md`](../.claude/skills/task-board/SKILL.md).
