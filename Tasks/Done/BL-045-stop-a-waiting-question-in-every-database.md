---
id: BL-045
title: Stop a waiting question in every database
priority: High
assignee: Claude
depends-on: []
touches: [Databases]
created: 2026-12-31
completed: 2026-12-31
---
# BL-045: Stop a waiting question in every database

## Goal

A question that is cancelled stops in the database too, also while it waits for its first row.

## Context

`IDatabaseSession.Run` takes a cancellation token, and every provider looks at it only between two rows. A question that counts for an hour gives no row in that hour. The MCP server needs this for BL-044 (audit finding AF-0004). Each database has its own way: `sqlite3_interrupt`, `SQLCancel`, `duckdb_interrupt`, a cancel request to PostgreSQL, `KILL QUERY` for MySQL and MariaDB, and `op_cancel` for Firebird.

## Acceptance criteria

- [x] A test in `ProviderContractTests` cancels a question that would run for a very long time, on every database that ScOWL reads. It ends with an `OperationCanceledException` within seconds.
- [x] The same session answers another question afterwards.
- [x] A question that is not cancelled opens no other connection and starts no thread.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: 32434daa 9467f01d 3b34f61f.
- 2026-12-31: Checked with real servers. SQLite, SQL Server, PostgreSQL, MySQL, MariaDB, Oracle, Firebird and DuckDB all stop within seconds, and the session goes on. 40 cancellations at moments around the end of a question never touched the next one.
- 2026-12-31: Doing -> Done. A cancelled question stops in every database, also while it waits for its first row.
