---
id: BL-088
title: Extend the Chinook ontology toward what people ask
priority: Normal
assignee: Claude
depends-on: [BL-087]
touches: [Wisdom/Ontologies/chinook]
created: 2026-12-31
completed: 2026-12-31
---
# BL-088: Extend the Chinook ontology toward what people ask

## Goal

The Chinook ontology covers what people would ask about.

## Context

`scowl coverage` shows what is not linked, and `scowl draft` gives a start, whose names and meanings are checked by hand. Technical columns may stay out.

## Acceptance criteria

- [x] New questions cover the new parts, each answer checked with plain SQL, and their tests pass.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: 30b5dcc0.
- 2026-12-31: Doing -> Done. Chinook links 56 of 64 columns in all 11 tables, with 5 new questions checked against SQL; all 283 tests pass.
