---
id: BL-127
title: The weekly run checks the public pulls without publishing, and publishes when scheduled
priority: Normal
assignee: Claude
depends-on: []
touches: [Nest/.github]
created: 2027-01-01
completed: 2027-01-01
---
# BL-127: The weekly run checks the public pulls without publishing, and publishes when scheduled

## Goal

A run of `weekly` with publishing off still pulls and verifies every public image, and a scheduled run publishes as decision 25 says.

## Context

ScOWLy's second item of 2027-01-01. Found on the way: a scheduled run has no `inputs`, and GitHub holds `null != false` to be
false, so the scheduled run would publish nothing and skip `pull`. Manual runs were not affected.

## Acceptance criteria

- [x] A `weekly` run with publishing off runs the `pull` jobs and they pass; the notes give its number.
- [x] `weekly.yml` publishes on every event but a manual run with publishing off.

## Notes

`weekly` run 53159240305 (this branch, publishing off) passed on its second attempt: 135 `verify` and 72 `pull` jobs, with
`merge` skipped. On the first attempt `verify` and `pull` of `firebird/airline` on x64 failed because the server's container
ended while starting. The cause is not known, and BL-129 makes the next one say why.

`dotnet format --verify-no-changes` also failed on `master`, which GitHub does not check. This branch fixes the layout.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 20d5283a 480d9c56.
- 2027-01-01: Doing -> Done. A weekly run with publishing off now pulls and verifies every public image, and a scheduled run publishes
