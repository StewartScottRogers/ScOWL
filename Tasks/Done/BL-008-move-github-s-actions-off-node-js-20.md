---
id: BL-008
title: Move GitHub's actions off Node.js 20
priority: Normal
assignee: Claude
depends-on: []
touches: [.github/workflows]
created: 2026-12-28
completed: 2026-12-29
---
# BL-008: Move GitHub's actions off Node.js 20

## Goal

The workflows run without the warning that Node.js 20 is deprecated.

## Context

GitHub warns in every run that `actions/checkout@v4` was made for Node.js 20. The other actions in the workflows need the same look.

## Acceptance criteria

- [x] Every action in `.github/workflows` is at a version that was made for a supported Node.js.
- [x] A run of `check.yml`, `release.yml` and `gource.yml` shows no such warning.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 31a5d0c9 8df6f9d6.
- 2026-12-29: Doing -> Done. Every action runs on Node.js 24, and runs of check.yml, release.yml and gource.yml show no warning. download-artifact@v8 runs only when a release is published, so its first real run is the next release.
