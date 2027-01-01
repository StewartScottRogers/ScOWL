---
id: BL-041
title: Skip the Mac when only the board or documents change
priority: Normal
assignee: Claude
depends-on: [BL-039]
touches: [.github/workflows/check.yml]
created: 2026-12-31
completed: 2026-12-31
---
# BL-041: Skip the Mac when only the board or documents change

## Goal

A pull request that changes only the task board or documents does not wait for a Mac.

## Context

Stewart agreed on 2026-12-31. GitHub has few Macs for all the repositories, and a check waited there for more than an hour. The ruleset requires "Build and test on macOS", and a job that is skipped by a condition counts as passed, so the ruleset can stay as it is.

## Acceptance criteria

- [x] A pull request that changes only files in `Tasks/`, or Markdown files that no test or package reads, skips the macOS job and can be merged.
- [x] A pull request that changes anything else runs the macOS job, and so does every push to `master` that changes anything else.
- [x] When it cannot be told what changed, the macOS job runs.
- [x] The other two jobs run for every pull request, as before.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: cd1903e8 78ea3828 ef96b571 1f4c990a.
- 2026-12-31: Doing -> Done. A change to only the board or to documents that no package holds no longer waits for a Mac. Seen on pull request 72.
