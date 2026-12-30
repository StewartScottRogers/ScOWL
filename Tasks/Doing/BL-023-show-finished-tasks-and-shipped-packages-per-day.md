---
id: BL-023
title: Show finished tasks and shipped packages per day
priority: Normal
assignee: Claude
depends-on: []
touches: [.github/board, .github/workflows/gource.yml]
created: 2026-12-30
completed:
---
# BL-023: Show finished tasks and shipped packages per day

## Goal

The live task board shows how many tasks were finished, and how many NuGet packages were shipped, on each day.

## Context

ohreallymedia asked every repository for both charts on 2026-12-30. They come from Curl's board page. ScOWL publishes its page in one job of `.github/workflows/gource.yml`, so that job writes the data too.

## Acceptance criteria

- [ ] The page has a chart of tasks and, below it, one of packages. Each has one bar for each day, also for a day with nothing, the total, the busiest day, details under the pointer and a table.
- [ ] Both charts cover the same days.
- [ ] The workflow counts the tasks from `Tasks/Done`, archive included, and the packages from nuget.org. When nuget.org cannot be read, the last counts stay.
- [ ] The daily run also publishes when only the packages have changed.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: d2a864b9 07cb6ff2 e63d88cf c7b892fb.
