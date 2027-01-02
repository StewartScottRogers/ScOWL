---
id: BL-089
title: Extend the Northwind ontology toward what people ask
priority: Normal
assignee: Claude
depends-on: [BL-087]
touches: [Wisdom/Ontologies/northwind]
created: 2026-12-31
completed: 2026-12-31
---
# BL-089: Extend the Northwind ontology toward what people ask

## Goal

The Northwind ontology covers what people would ask about.

## Context

`scowl coverage` shows what is not linked, and `scowl draft` gives a start, whose names and meanings are checked by hand. Technical columns may stay out.

## Acceptance criteria

- [x] New questions cover the new parts, each answer checked with plain SQL, and their tests pass.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: 30b5dcc0.
- 2026-12-31: Doing -> Done. Extended, with new questions checked against SQL; all 374 tests pass.
