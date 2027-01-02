---
id: BL-071
title: Bound what a cancelled call can still wait for
priority: Normal
assignee: claude
depends-on: []
touches: [Databases/**]
created: 2027-01-01
completed:
---
# BL-071: Bound what a cancelled call can still wait for

## Goal

A cancelled call ends within a few seconds on every database, even when the server no longer answers.

## Context

Found in the review of pull request #94 (BL-060); read from the code, not reproduced. SQL Server and Oracle only try `SQLCancel` while tables and keys are read. The second connection that asks PostgreSQL or MySQL to stop can take 15 seconds to connect, and closing waits for it. Abandoned Oracle connects have no upper limit. Several of the new paths have no test of their own: `Abandonment.Wait` in the ODBC and Oracle opens, and closing after sign-in for MySQL and Firebird.

## Acceptance criteria

- [ ] A test with a silent stand-in server shows a cancelled PostgreSQL and MySQL call end within 8 seconds when the connection that asks it to stop gets no reply.
- [ ] A test shows that closing a signed-in connection after a cancel ends a MySQL and a Firebird call.
- [ ] README.md says for SQL Server and Oracle what happens when the server no longer answers, and a test or a note in the task supports it.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: d4761c72 f8478f8f 1e9c1b2f.
