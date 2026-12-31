---
id: BL-039
title: Find out why MySQL tests time out on GitHub
priority: Normal
assignee: Claude
depends-on: []
touches: [Databases/Network, Databases/ProviderContractTests.cs, Databases/MySql, .github/workflows/check.yml]
created: 2026-12-31
completed: 2026-12-31
---
# BL-039: Find out why MySQL tests time out on GitHub

## Goal

The MySQL and MariaDB tests no longer fail on GitHub because a server is slow to answer.

## Context

On 2026-12-31 the check on `master` failed in the Linux job, and the same files had passed in pull request 60. Running the job again passed. It held up the release of 0.4.0-preview.6.

Two tests of `ScOWL.Databases.MySql.IntegrationTests` failed, after 15 seconds each:

- `Run_UnknownColumn_SaysWhatTheDatabaseSaid`: "The MySQL server did not answer within 15 seconds."
- `Open_ManySessionsAtOnce_Work`: the connection was lost during sign-in, and other sessions reported "The server and this computer could not agree on how to encrypt."

The log is in run 53010122047, attempt 1. The cause is not known. Either the server was too busy, because the job runs six database servers and all test projects at once, or `MySqlConnection` has a fault when many sessions open together. The second one would also hurt users, so rule it out first.

## Acceptance criteria

- [x] The log of this task says what the cause was, with the measurement that shows it.
- [x] If the cause is in `Databases/MySql`, a test fails without the fix and passes with it.
- [x] `Open_ManySessionsAtOnce_Work` still opens 20 sessions at once, and no test is skipped or removed.
- [x] The Linux job of the check passes five times in a row.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: d87f92a6 1049c6eb dbdbb19b b593962b.
- 2026-12-31: The cause is in ScOWL, not in the server. `ServerSocket.Connect` connected asynchronously, and needed free threads of the shared pool. MySQL, MariaDB, PostgreSQL and Firebird use it. When the pool was full of sessions that waited, nothing finished, although the server had answered.
- 2026-12-31: Measured on Linux with 4 processors against a healthy MySQL 8.4. A full pool: 11 of 20 sessions failed with "did not answer within 15 seconds", and the slowest took 25 seconds. 80 sessions at once on the pool, ten rounds, with busy processors: 48 failed with "could not agree on how to encrypt", after 17 to 30 seconds. With the fix, none failed in either, and the slowest took 0.02 and 0.5 seconds.
- 2026-12-31: `ServerSocketTests` fails without the fix and passes with it.
- 2026-12-31: Doing -> Done. Opening a connection needs no free thread of the shared pool any more. The Linux job of run 53043234598 passed five times in a row.
