---
id: BL-025
title: Do the first audit and gap check
priority: High
assignee: Claude
depends-on: []
touches: [Audit, Gap]
created: 2026-12-30
completed: 2026-12-30
---
# BL-025: Do the first audit and gap check

## Goal

The Audit and Gaps tabs of the live board show what a first check of ScOWL found.

## Context

Stewart asked for it on 2026-12-30. `Audit/README.md` and `Gap/README.md` say how to write a finding. The check only finds and reports. Fixing is for later tasks, after Stewart has decided on each finding.

## Acceptance criteria

- [x] The code, the tests, the security and the documents of ScOWL were checked, and every fault found is a file in `Audit/Findings` that says how to see it.
- [x] SPARQL 1.1 `SELECT`, R2RML and OWL were compared with what ScOWL accepts, by asking the program, and every gap is in a file in `Gap/Findings`.
- [x] Every finding was reproduced with version 0.4.0-preview.2 or newer.
- [x] `Audit/README.md` and `Gap/README.md` say when the check was done, what it covered and what it did not.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: ce6b523a a1c75753 82e3c493 5b8a0290.
- 2026-12-30: Doing -> Done. Nine audit findings and twelve gaps wait for Stewart's decision on the live board.
