---
id: BL-007
title: wideworldimporters loads in every engine
priority: Normal
assignee: Claude
depends-on: [BL-004]
touches: [Datasets/wideworldimporters, Tool]
created: 2026-12-30
completed: 2026-12-31
---
# BL-007: wideworldimporters loads in every engine

## Goal

`wideworldimporters` prepares and verifies in all eight engines.

## Context

Stewart asked on 2026-12-30 for every dataset in every engine.

## Acceptance criteria

- [x] `scowl-nest verify <engine>/wideworldimporters` passes for every engine.
- [x] README.md lists the new images and files.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-31: Backlog -> Doing. Last engines being added Criteria at claim: ee827732 fd16cc7a.
- 2026-12-31: Doing -> Done. Verified in all eight engines; every row and known answer
