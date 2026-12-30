---
id: BL-022
title: Take the message script that archives
priority: Normal
assignee: Claude
depends-on: []
touches: [Messages]
created: 2026-12-29
completed: 2026-12-29
---
# BL-022: Take the message script that archives

## Goal

ScOWL's message list stays small, because finished messages move to a monthly archive.

## Context

ohreallymedia asked every repository on 2026-12-29 to copy its `Messages/messages.sh` and `Messages/README.md`. Both are the same in every repository. `Links.md` stays ScOWL's own.

## Acceptance criteria

- [x] Both files are the same as on ohreallymedia's main branch.
- [x] `sh Messages/messages.sh check` works with the new script.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 88f1dfc4 72f41e43.
- 2026-12-29: Doing -> Done. The script is the same as ohreallymedia's. It lists finished messages older than 14 days in Archive/YYYY-MM.
