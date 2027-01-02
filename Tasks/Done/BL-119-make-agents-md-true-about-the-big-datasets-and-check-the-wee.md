---
id: BL-119
title: Make AGENTS.md true about the big datasets and check the weekly limits
priority: Normal
assignee: Claude
depends-on: []
touches: [Nest/AGENTS.md]
created: 2026-12-31
completed: 2026-12-31
---
# BL-119: Make AGENTS.md true about the big datasets and check the weekly limits

## Goal

AGENTS.md is true about the big datasets, and what may stop the weekly check is written down.

## Context

All datasets went into all engines on 2026-12-31. AGENTS.md still promises the same names everywhere and gives old sizes and times, and `weekly.yml` has not run with the new databases.

## Acceptance criteria

- [x] AGENTS.md says which names, values and column types differ between engines.
- [x] AGENTS.md gives the time and disk that the largest databases need.
- [x] The task's notes compare `weekly.yml`'s limits with what the new databases need.

## Notes

`weekly.yml` against the new databases, read on 2026-12-31. Not run yet, so nothing here is proven.

- **Disk is the risk.** GitHub documents 14 GB of disk for a standard Linux runner. `oracle/airline` makes an 11.7 GB image, beside the Oracle base image and the unpacked rows. The other large Oracle images are 9.6 and 9.9 GB. Runners often have more free than documented; that is unchecked.
- **Time looks enough.** `verify` jobs have 90 minutes. The longest here were about 18 minutes (`firebird/airline`, build and check) and 24 minutes (`duckdb/wideworldimporters`), on a faster computer.
- **The `pull` job has 30 minutes** for each public image, and `firebird/airline` took about 4 minutes to check here.
- **The matrix fits:** 135 jobs, and GitHub allows 256.

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: 7b2e51dc fcb19ccf 8f4c7baa.
- 2026-12-31: Doing -> Done. AGENTS.md states the differences, times and sizes; the weekly limits are in the notes, with disk as the open risk
