# Audit findings

A finding is something wrong in ScOWL that was found by checking it: a wrong answer, a security fault, a test that proves nothing, or a document that is not true. Each one is a file in `Audit/Findings`, and a card on the Audit tab of the [live task board](https://stewartscottrogers.github.io/ScOWL/board/#audit). Everything written here is public.

The file is named `AF-0001-a-few-words.md`, with the next free number, and starts like this:

```
---
title: One sentence that says what is wrong
status: proposed
area: code, tests, security or documents
severity: High, Medium or Low
tasks:
---
```

Below that, say how anybody can see it: the command, what happened and what was expected.

| Status | Means |
|---|---|
| `proposed` | Waits for Stewart |
| `accepted` | Will be fixed. `tasks` names the tasks that do it, such as `BL-030, BL-031`. When they are all done, the board shows that a new check is due |
| `deferred` | Later |
| `blocked` | Waits for something else |
| `rejected` | Will not be fixed. Say why |
| `closed` | Checked again after the fix, and gone |

A status changes through a pull request, like everything on `master`.
