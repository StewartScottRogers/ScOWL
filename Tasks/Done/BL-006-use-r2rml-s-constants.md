---
id: BL-006
title: Use R2RML's constants
priority: Normal
assignee: Claude
depends-on: []
touches: [Mapping, Query]
created: 2026-12-28
completed: 2026-12-29
---
# BL-006: Use R2RML's constants

## Goal

A mapping can give a fixed value with `rr:constant`, and with the short forms `rr:subject`, `rr:predicate` and `rr:object`.

## Context

The README lists constants as not working yet. Start in `Mapping/`.

## Acceptance criteria

- [x] Tests cover a constant subject, predicate and object, as an IRI and as a literal.
- [x] A question that filters on a constant value gets the right answers on all three databases.
- [x] The README no longer lists constants as missing.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: f488052b cc231879 e91733f9.
- 2026-12-29: Doing -> Done. A mapping can give a fixed subject, predicate and object, in the long and the short form. The random questions now have such a mapping, and agree with the standard on SQL Server, PostgreSQL and SQLite.
