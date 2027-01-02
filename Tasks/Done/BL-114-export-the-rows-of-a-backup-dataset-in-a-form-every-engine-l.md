---
id: BL-114
title: Export the rows of a backup dataset in a form every engine loads
priority: High
assignee: Claude
depends-on: []
touches: [Nest/Tool]
created: 2026-12-30
completed: 2026-12-30
---
# BL-114: Export the rows of a backup dataset in a form every engine loads

## Goal

One command writes the rows of a backup dataset to files that every engine can load.

## Context

Stewart asked on 2026-12-30 for every dataset in every engine. Three datasets come only as a backup or dump. Types that only one engine has (geography, xml, hierarchyid, jsonb, ranges, arrays) are carried as text.

## Acceptance criteria

- [x] A decision in Docs/Decisions says how each such type is carried.
- [x] A test loads exported rows into SQLite and compares every value.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: ad63e488 20a9926d.
- 2026-12-30: Doing -> Done. Export, type rules and loading work: sqlite and duckdb hold all three backup datasets.
