---
id: BL-014
title: Show lanes on the live task board
priority: Normal
assignee: Claude
depends-on: [BL-013]
touches: [.github/board]
created: 2026-12-29
completed: 2026-12-29
---
# BL-014: Show lanes on the live task board

## Goal

The live task board shows a card for each task that is being worked on right now, as Snip's board does.

## Context

Stewart asked for it on 2026-12-29. Snip's page is `.github/board/site/index.html` in its repository. `publish-status.ps1` (BL-013) publishes what the cards need.

## Acceptance criteria

- [x] Above the columns, the page shows a card for each lane in `status.json`: the task with a link, the step, how long it has been running, and how old the report is.
- [x] The page says so when the work has ended, when the report is older than 30 minutes, and when there is no report.
- [x] The page still refreshes every two minutes.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 6ff8859c 013a053f ef49fede.
- 2026-12-29: Doing -> Done. The page draws a card for each lane in status.json. Tried in Chrome with a live, a stale, an ended and a missing report.
