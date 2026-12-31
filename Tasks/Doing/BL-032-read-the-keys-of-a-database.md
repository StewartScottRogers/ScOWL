---
id: BL-032
title: Read the keys of a database
priority: Normal
assignee: Claude
depends-on: []
touches: [Databases]
created: 2026-12-30
completed:
---
# BL-032: Read the keys of a database

## Goal

A provider can say which columns are the primary key of a table, and which columns point to another table.

## Context

ScOWLy asked for four commands, and Stewart approved all of them on 2026-12-31: `explain`, `draft`, `test` and `coverage`. `draft` needs the keys to make IRIs and links. ScOWL reads only tables, columns and types today.

## Acceptance criteria

- [ ] A test in `ProviderContractTests` finds a primary key of one column, one of two columns, a foreign key, and a table without a key. It passes on all eight databases.
- [ ] Only `SELECT` statements are used, or `PRAGMA` functions inside a `SELECT` in SQLite.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: e648d26e 5610c2d8.
