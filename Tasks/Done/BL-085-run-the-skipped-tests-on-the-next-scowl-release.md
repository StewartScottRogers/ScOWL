---
id: BL-085
title: Run the skipped tests on the next ScOWL release
priority: Normal
assignee: Claude
depends-on: []
touches: [Wisdom/Tests/Directory.Packages.props]
created: 2026-12-30
completed: 2026-12-30
---
# BL-085: Run the skipped tests on the next ScOWL release

## Goal

MySQL, MariaDB, DuckDB and Firebird are tested.

## Context

Waits for a release of `ScOWLy.ScOWL.Api` after 0.4.0-preview.1. See GF-0018.

## Acceptance criteria

- [x] `dotnet test --solution Tests/Contracts.slnx` with `SCOWL_WISDOM_DOCKER=all` skips no test.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Blocked. Waits for ScOWL to release; ScOWLy passed the request on.
- 2026-12-30: Blocked -> Doing. Criteria at claim: 45fc1692.
- 2026-12-30: Doing -> Done. With ScOWLy.ScOWL.Api 0.4.0-preview.2 all 248 tests pass on this computer, none skipped.
