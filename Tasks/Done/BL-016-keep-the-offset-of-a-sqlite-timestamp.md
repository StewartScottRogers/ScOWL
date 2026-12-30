---
id: BL-016
title: Keep the offset of a SQLite timestamp
priority: High
assignee: Claude
depends-on: []
touches: [Databases/Sqlite, Query]
created: 2026-12-29
completed: 2026-12-29
---
# BL-016: Keep the offset of a SQLite timestamp

## Goal

A SQLite `TIMESTAMP` that is stored with an offset is answered with that offset, and the answer is the same on every computer.

## Context

[Issue 14](https://github.com/StewartScottRogers/ScOWL/issues/14), reported by ScOWLy. `2026-01-31 23:30:00+02:00` is answered in the local time of the computer that runs ScOWL, without its offset, and a `Z` is dropped too. `ColumnKinds.Convert` in `Databases/Sqlite` parses with `DateTimeStyles.RoundtripKind`, which gives a local `DateTime` for a text with an offset. `TermShape.Write` in `Query/` then writes a `DateTime` without any zone.

## Acceptance criteria

- [x] Tests show that `2026-01-31 23:30:00+02:00` is answered as `2026-01-31T23:30:00+02:00`, `2026-01-31T21:30:00Z` as `2026-01-31T21:30:00Z`, and `2026-01-31 21:30:00` as `2026-01-31T21:30:00`.
- [x] The example of issue 14 gives the same answers with `TZ` set to `UTC`, `Europe/Amsterdam` and `America/Phoenix`.
- [x] The README says how a `FILTER` and `ORDER BY` treat timestamps with different offsets on SQLite.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: a66da295 540d09fe ac6ec5b0.
- 2026-12-29: Doing -> Done. A SQLite timestamp keeps the offset that it is stored with, and is the same on every computer. A PostgreSQL timestamptz, which was written without a zone, now ends in Z.
