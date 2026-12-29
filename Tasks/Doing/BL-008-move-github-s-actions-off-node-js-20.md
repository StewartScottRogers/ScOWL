---
id: BL-008
title: Move GitHub's actions off Node.js 20
priority: Normal
assignee: Claude
depends-on: []
touches: [.github/workflows]
created: 2026-12-28
completed:
---
# BL-008: Move GitHub's actions off Node.js 20

## Goal

The workflows run without the warning that Node.js 20 is deprecated.

## Context

GitHub warns in every run that `actions/checkout@v4` was made for Node.js 20. The other actions in the workflows need the same look.

## Acceptance criteria

- [ ] Every action in `.github/workflows` is at a version that was made for a supported Node.js.
- [ ] A run of `check.yml`, `release.yml` and `gource.yml` shows no such warning.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 31a5d0c9 8df6f9d6.
