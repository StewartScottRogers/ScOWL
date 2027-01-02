---
description: Do the next ready task on the board, or a named one, up to a merged pull request.
argument-hint: "[BL-### | all]"
---
Work on the task board. Task: **$ARGUMENTS**

1. Read `.claude/skills/task-board/SKILL.md`. Its rules are binding.
2. Take the task that was named. Without a name, or with `all`, take what the script's `next` prints, and leave out with `-Skip` each task that already has an open pull request. When none is ready, say what the waiting ones wait for, and stop.
3. Follow "Working on a task" there. The task file says what done means.
4. Before the merge, the build, all tests, `dotnet format ScOWL-Nest.slnx --verify-no-changes` and the script's `check` must pass.

With `all`, go on with the next task until none is ready or one ends in `Blocked`.

Report the task's ID, what works now, and the pull request.
