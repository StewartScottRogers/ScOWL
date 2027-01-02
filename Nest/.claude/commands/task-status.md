---
description: Show the task board - what is ready, what is in progress, what waits, and what needs Stewart.
---
Run `pwsh .claude/skills/task-board/task-board.ps1 status` and `gh pr list`. Then summarize, in this order:

1. **In progress:** tasks in `Doing`, and tasks with an open pull request whose branch starts with their ID.
2. **Ready**, in the order they will be taken.
3. **Waiting**, and for which task.
4. **Needs Stewart:** the tasks assigned to Stewart, and the `Blocked` ones whose last `Log` line names Stewart.
5. **Deferred:** only how many.

Keep it short.
