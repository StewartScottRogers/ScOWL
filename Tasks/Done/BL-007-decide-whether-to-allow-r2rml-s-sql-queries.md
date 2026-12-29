---
id: BL-007
title: Decide whether to allow R2RML's SQL queries
priority: Low
assignee: Claude
depends-on: []
touches: [Mapping]
created: 2026-12-28
completed: 2026-12-29
---
# BL-007: Decide whether to allow R2RML's SQL queries

## Goal

It is written down whether ScOWL accepts `rr:sqlQuery`, and how it stays read-only if it does.

## Context

ScOWL promises that it can create no SQL but `SELECT`. With `rr:sqlQuery`, SQL from an ontology file would reach the database. On SQL Server nothing but the login would then stop a change.

## Acceptance criteria

- [x] The README says whether `rr:sqlQuery` is accepted and why.
- [x] If it is accepted, a task for the work is on the board, and names the safeguard on each database.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: bbc90631 062c8887.
- 2026-12-29: Doing -> Done. Decided: rr:sqlQuery stays refused, because no SQL from a file may reach a database. The README and the message say why, and to use a view instead.
