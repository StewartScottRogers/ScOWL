---
id: BL-009
title: Make AGENTS.md true about the big datasets and check the weekly limits
priority: Normal
assignee: Claude
depends-on: []
touches: [AGENTS.md]
created: 2026-12-31
completed:
---
# BL-009: Make AGENTS.md true about the big datasets and check the weekly limits

## Goal

AGENTS.md is true about the big datasets, and what may stop the weekly check is written down.

## Context

All datasets went into all engines on 2026-12-31. AGENTS.md still promises the same names everywhere and gives old sizes and times, and `weekly.yml` has not run with the new databases.

## Acceptance criteria

- [ ] AGENTS.md says which names, values and column types differ between engines.
- [ ] AGENTS.md gives the time and disk that the largest databases need.
- [ ] The task's notes compare `weekly.yml`'s limits with what the new databases need.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: 7b2e51dc fcb19ccf 8f4c7baa.
