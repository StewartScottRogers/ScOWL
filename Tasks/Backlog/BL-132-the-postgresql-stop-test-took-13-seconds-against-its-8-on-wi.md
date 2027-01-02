---
id: BL-132
title: The PostgreSQL stop test took 13 seconds against its 8 on Windows, although it runs alone
priority: Normal
assignee: Claude
depends-on: []
touches: [Databases/PostgreSql]
created: 2027-01-02
completed:
---
# BL-132: The PostgreSQL stop test took 13 seconds against its 8 on Windows, although it runs alone

## Goal

`Query_CancelledAndTheRequestToStopGetsNoReply_Ends` passes on a busy Windows runner with its bound of 8 s unchanged.

## Context

It took 12.8 s on Windows on 2027-01-02, on pull request 123, whose change is in `Query` only. It already runs with no test of its project beside it (BL-071), so other projects' tests or the runner slow it, or something in the stop waits for the shared thread pool, as BL-130 found in `scowl-mcp`. The cause is not known. The bound is a test gate: do not raise it.

## Acceptance criteria

- [ ] The cause of the delay is found and said here, with no bound raised and no test dropped.

## Notes

## Log

- 2027-01-02: Created.
