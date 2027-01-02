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

The cause is not found. What is known (2027-01-02):

- The failure was 30.9 s against 30 s on pull request 121, on Windows. The single number did not say which part was slow.
- On a developer's computer with Windows the question ends 3 to 15 ms after the cancel. The test program's peak was 92 MB, with about one processor busy, so memory is not the cause.
- On GitHub's Windows runners the test passed 150 times alone (longest 5 s) and 150 times beside 4 busy processes (longest 4 s). Beside 12, the job ran out of its 45 minutes with no failure printed.
- Those runners can stall for long: on pull request 126, which changed only documents, a test host did not connect within 90 s. That this also slowed the test is a guess.
- The test now says in a failure when the cancel came, when the question ended and how much processor time was used. A late cancel, or little processor time, points at the runner. A long stop with much processor time points at DuckDB or ScOWL.

## Log

- 2027-01-02: Created.
- 2027-01-02: Backlog -> Doing. Criteria at claim: fd2c5c65.
- 2027-01-02: Doing -> Blocked. Waits for the test to fail again; its message then says which part was slow. Whoever sees that failure takes the task up again
