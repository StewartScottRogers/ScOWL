---
id: BL-002
title: Run the skipped tests on the next ScOWL release
priority: Normal
assignee: Claude
depends-on: []
touches: [Tests/Directory.Packages.props]
created: 2026-12-30
completed:
---
# BL-002: Run the skipped tests on the next ScOWL release

## Goal

MySQL, MariaDB, DuckDB and Firebird are tested.

## Context

Waits for a release of `ScOWLy.ScOWL.Api` after 0.4.0-preview.1. See GF-0001.

## Acceptance criteria

- [ ] `dotnet test --solution Tests/Contracts.slnx` with `SCOWL_WISDOM_DOCKER=all` skips no test.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Blocked. Waits for ScOWL to release; ScOWLy passed the request on.
- 2026-12-30: Blocked -> Doing. Criteria at claim: 45fc1692.
