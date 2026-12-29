---
description: Move finished tasks from Tasks/Done into a dated folder.
argument-hint: "[days]"
---
Archive finished tasks. Days: **$ARGUMENTS**

With a number, run `pwsh .claude/skills/task-board/task-board.ps1 archive -OlderThanDays <days>`. Without one, run it with `-WhenDoneIsLong`, which moves them all once `Done` holds more than 20.

Report the folder and the IDs, or why nothing moved. Commit the move on a branch with a pull request.
