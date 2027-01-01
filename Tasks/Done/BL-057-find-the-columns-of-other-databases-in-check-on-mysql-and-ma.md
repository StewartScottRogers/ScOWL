---
id: BL-057
title: Find the columns of other databases in check on MySQL and MariaDB
priority: High
assignee: Claude
depends-on: []
touches: [Databases/MySql, Databases/MariaDb, README.md]
created: 2027-01-01
completed: 2027-01-01
---
# BL-057: Find the columns of other databases in check on MySQL and MariaDB

## Goal

`scowl check`, `coverage` and `draft` on MySQL and MariaDB see the tables that a mapping names in another database than the one of the connection, as `ask` does.

## Context

Reported by ScOWL-Wisdom through ScOWLy, on 0.4.0-preview.7: `check` says "0 of 315 linked columns are in the database", although `ask` answers. The suspected cause, unchecked, is the filter `TABLE_SCHEMA = DATABASE()` in `MySqlSession.cs`.

## Acceptance criteria

- [x] A test with a mapping that names a table of another database: `check` finds its columns, on MySQL and MariaDB.
- [x] The README says truly which tables `check`, `coverage` and `draft` read.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 4ccbc13b 263528f6.
- 2027-01-01: Doing -> Done. check and coverage on MySQL and MariaDB read the databases that a mapping names, and ask knows their column types. Seen and not changed: a table written with wrong capitals passes check on MariaDB and fails in ask.
