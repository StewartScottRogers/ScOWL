---
id: BL-013
title: Publish a live status for the factory tour
priority: Normal
assignee: Claude
depends-on: []
touches: [.claude/skills/task-board, .github/gource, .github/workflows, CLAUDE.md, Tasks/README.md]
created: 2026-12-29
completed: 2026-12-29
---
# BL-013: Publish a live status for the factory tour

## Goal

The factory tour shows which task ScOWL is working on while the work goes on.

## Context

ScOWLy asked for this in a message on 2026-12-29, and Stewart agreed the same day. The tour (https://www.ohreallymedia.com/factory/) reads `status.json` on the branch `board`, and believes a report for 30 minutes. Curl, Surl and Snip publish the same file.

## Acceptance criteria

- [x] `publish-status.ps1` writes `status.json` in the shape that Curl publishes, with the open tasks' IDs, titles and start times.
- [x] It never changes the checkout, and `-End` or two hours without a restart say that work has ended.
- [x] The `board` branch is left out of the Gource video, and does not make the daily run render again.
- [x] `CLAUDE.md` says when to run it.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: bd873bdb bb1437be 9f9118ac cf034166.
- 2026-12-29: Doing -> Done. publish-status.ps1 writes status.json on the branch board. Tried once, with -Watch and with -End; the tour's address answers.
