---
id: BL-001
title: Add the task board
priority: Normal
assignee: Claude
depends-on: []
touches: [Tasks, .claude, .github, CLAUDE.md, README.md, ScOWL.slnx]
created: 2026-12-28
completed: 2026-12-28
---
# BL-001: Add the task board

## Goal

Everybody can see what is planned, in progress and done, as in Curl, Surl and Snip.

## Context

Stewart asked for it on 2026-12-28. The script comes from Snip and the live page from Surl.

## Acceptance criteria

- [x] `task-board.ps1 check` and `Test-TaskBoard.ps1` pass, and GitHub runs both for every pull request.
- [x] The README links to the live board, and `gource.yml` publishes its page.
- [x] The solution still builds, and its format check passes, with `Tasks/Tasks.shproj` in it.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: bd6790ac 37472d08 8f7e09e9.
- 2026-12-28: Doing -> Done. ScOWL has a board with rules, commands, a checked script and a live page.
