---
id: BL-017
title: The weekly run checks the public pulls without publishing, and publishes when scheduled
priority: Normal
assignee: Claude
depends-on: []
touches: [.github]
created: 2027-01-01
completed:
---
# BL-017: The weekly run checks the public pulls without publishing, and publishes when scheduled

## Goal

A run of `weekly` with publishing off still pulls and verifies every public image, and a scheduled run publishes as decision 25 says.

## Context

ScOWLy's second item of 2027-01-01. Found on the way: a scheduled run has no `inputs`, and GitHub holds `null != false` to be
false, so the scheduled run would publish nothing and skip `pull`. Manual runs were not affected.

## Acceptance criteria

- [ ] A `weekly` run with publishing off runs the `pull` jobs and they pass; the notes give its number.
- [ ] `weekly.yml` publishes on every event but a manual run with publishing off.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 20d5283a 480d9c56.
