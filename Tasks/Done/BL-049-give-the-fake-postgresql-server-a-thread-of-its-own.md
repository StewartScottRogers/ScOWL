---
id: BL-049
title: Give the fake PostgreSQL server a thread of its own
priority: Normal
assignee: Claude
depends-on: []
touches: [Databases/PostgreSql]
created: 2026-12-31
completed: 2027-01-01
---
# BL-049: Give the fake PostgreSQL server a thread of its own

## Goal

The PostgreSQL connection tests do not fail because the test process has no free thread.

## Context

On 2027-01-01 three encrypted tests of `PostgreSqlConnectionTests` failed on Windows on `master` (run 53100927548, attempt 1), each after 15 seconds with "The PostgreSQL server did not answer". The same code had passed in pull request 75, and the second attempt passed. It held up the release of 0.4.0-preview.7.

The likely cause, not yet measured: `Serve` runs the fake server with `Task.Run`, so it waits for a thread of the shared pool. Measure first, as BL-039 did, and rule out a fault in `Databases/Network`.

## Acceptance criteria

- [x] The log of this task says what the cause was, with the measurement that shows it.
- [x] A test or a measurement fails without the fix and passes with it.
- [x] No test is skipped or removed.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: d87f92a6 caf98a4a 3deaff72.
- 2027-01-01: The cause is in the test, not in ScOWL: the fake server waited for a thread of the shared pool. Measured on Windows: with every pool thread taken, an encrypted connection to it failed after 15 seconds with the same "did not answer" as on GitHub. With a thread of its own for the server it succeeds with the pool still full, so ScOWL needs no pool thread to connect or encrypt. `Open_NoFreeThreadInThePool_NeedsNone` keeps that true. The 34 tests passed five times in a row.
- 2027-01-01: Doing -> Done. The fake PostgreSQL server has a thread of its own, so a full thread pool no longer fails the connection tests.
