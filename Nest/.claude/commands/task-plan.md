---
description: Split a request into tasks on the board, in Tasks/Backlog. Starts none of them.
argument-hint: <what should be planned>
---
Plan this as tasks: **$ARGUMENTS**

1. Read `.claude/skills/task-board/SKILL.md`. Its rules are binding.
2. Run the script's `status`, and read the code where the work would land. Do not file what the board already has.
3. Split the request so that one pull request delivers each task. Prefer tasks whose `touches` do not overlap, so that several agents can work at once. Use `depends-on` only when one task really needs the other.
4. Create each one with the script's `new`, and fill in its goal, context and acceptance criteria. No comment of the template may stay.
5. Run the script's `check`, and commit the tasks on a branch with a pull request.

Report the tasks as a table: ID, title, assignee, what it depends on. Then say which one `next` names.
