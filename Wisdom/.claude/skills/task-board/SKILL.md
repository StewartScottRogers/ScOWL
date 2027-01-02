---
name: task-board
description: Rules and script of ScOWL-Wisdom's task board, where each task is one Markdown file under Tasks/ and its folder is its status. Use before creating, claiming, moving, finishing or archiving a task, when asked what to work on next, and before editing anything under Tasks/.
---
# Task board

- One task is one file: `Tasks/<State>/BL-###-<slug>.md`. **The folder is the status.** Never add a status field.
- IDs are one sequence, the archive included. They are never reused. Let the script give them.
- Move tasks only with the script. Never use `git mv` or an editor for it, and never work around a refusal: it says something about the task.
- Everything written here is public.

## The script

```
pwsh .claude/skills/task-board/task-board.ps1 <command>
```

| Command | Options | Does |
|---|---|---|
| `status` | | Shows the board, and what each waiting task waits for |
| `next` | `-Skip BL-001,BL-002` | Names the task to take: the highest priority first, then the one most others wait for. Never one that overlaps a task in `Doing` |
| `capacity` | | Says how many tasks could be in progress at once |
| `new` | `-Title`, `-Priority`, `-Assignee`, `-DependsOn`, `-Touches` | Creates a task in `Backlog` |
| `move` | `-Id`, `-To`, `-Reason` | Moves a task. Every move but the one to `Doing` needs a reason |
| `dedupe` | `-Since <ref>` | Gives new tasks other IDs when `origin/master` has taken theirs |
| `archive` | `-OlderThanDays`, `-WhenDoneIsLong` | Moves finished tasks into `Done/<yyyy-MM-dd>/` |
| `check` | | Finds mistakes on the board. GitHub runs it for every push |

## The fields

| Field | Values |
|---|---|
| `priority` | `High`, `Normal` or `Low` |
| `assignee` | `Claude`, or `Stewart` for a decision or an action that only Stewart can take: spending money, accepting terms, publishing, loosening a rule of the repository |
| `depends-on` | The tasks that must be done first |
| `touches` | The folders or files it will change, such as `[Query, Databases/Sql]`. Two tasks whose `touches` overlap never run at once. Empty means it may change anything. Files in `Tasks/SharedListFiles.txt` do not count |

The body has `Goal`, `Context`, `Acceptance criteria`, `Notes` and `Log`. `Log` stays last, and lines are only added to it.

## A good task

- One pull request delivers it. If its goal needs "and then", split it.
- Somebody new to it could finish it without asking a question.
- Each acceptance criterion can be checked in the repository: a test, a command and its result, or a sentence in a document. "Works correctly" is not one.

## Working on a task

Work goes straight to `master`, which the live board reads.

1. `git pull`. A task already in `Doing` is somebody else's.
2. Move the task to `Doing`, commit and push at once, so that others see it is taken.
3. Do the work. Tick a criterion only after checking it. Never reword one during the work: the script then refuses `Done`. To change one, move the task back to `Backlog` and claim it again.
4. `dotnet run check.cs` and the tests of what changed must pass. Move the task to `Done` with a line that says what now works, commit and push.
5. If it cannot be finished, move it to `Blocked`, and say what is missing and who can change that.

Work found on the way becomes a new task when it is a security fault, lost data, a crash, a wrong answer, or something a user reported. Fix it on the spot when it is small and in the same code.
