---
id: BL-113
title: Oracle holds gaps and names, with its differences stated
priority: High
assignee: Claude
depends-on: []
touches: [Nest/Engines/oracle, Nest/Tool]
created: 2026-12-30
completed: 2026-12-30
---
# BL-113: Oracle holds gaps and names, with its differences stated

## Goal

`oracle/gaps` and `oracle/names` prepare and verify.

## Context

Stewart asked on 2026-12-30 for every dataset in every engine. Oracle stores empty text as a missing value and allows no double quote inside a name. Stewart decided to fill the cells and state the differences.

## Acceptance criteria

- [x] `scowl-nest verify oracle/gaps` and `verify oracle/names` pass.
- [x] README.md and `describe` say how these two differ from the other engines.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 88a34c43 7c7800e0.
- 2026-12-30: Doing -> Done. oracle/gaps and oracle/names prepare and verify, and say how they differ.
