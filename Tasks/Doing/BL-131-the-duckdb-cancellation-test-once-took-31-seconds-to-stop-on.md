---
id: BL-131
title: The DuckDB cancellation test once took 31 seconds to stop on Windows
priority: Normal
assignee: Claude
depends-on: []
touches: [Databases]
created: 2027-01-02
completed:
---
# BL-131: The DuckDB cancellation test once took 31 seconds to stop on Windows

## Goal

Cancelling an endless DuckDB question stops it well within the 30 s that the contract test allows, also on a busy Windows runner.

## Context

`Run_CancelledWhileItWaits_StopsAndLeavesTheSessionUsable` took 30.9 s on Windows on 2027-01-02, on pull request 121, against its bound of 30 s (cancelled after 2 s). The cause is not known. Start at `Databases/ProviderContractTests.cs` and `Databases/Abstractions/ScOWL.Databases.Abstractions.UnitLibrary/Interruption.cs`, which interrupts from a thread of its own. The bound is a test gate: do not raise it.

## Acceptance criteria

- [ ] The cause of the 31 s is found and said here, with no bound raised and no test dropped.

## Notes

## Log

- 2027-01-02: Created.
- 2027-01-02: Backlog -> Doing. Criteria at claim: fd2c5c65.
