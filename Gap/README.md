# Gaps

A finding is something that SPARQL, R2RML, OWL or a database can do and ScOWL cannot yet. Each one is a file in `Gap/Findings`, and a card on the Gaps tab of the [live task board](https://stewartscottrogers.github.io/ScOWL/board/#gaps). Everything written here is public.

The file is named `GF-0001-a-few-words.md`, with the next free number, and starts like this:

```
---
title: One sentence that says what is missing
status: proposed
area: SPARQL, R2RML, OWL or databases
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
