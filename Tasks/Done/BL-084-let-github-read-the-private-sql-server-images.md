---
id: BL-084
title: Let GitHub read the private SQL Server images
priority: High
assignee: Claude
depends-on: []
touches: [Wisdom/.github/workflows/check.yml]
created: 2026-12-30
completed: 2026-12-30
---
# BL-084: Let GitHub read the private SQL Server images

## Goal

The GitHub check runs the SQL Server tests.

## Context

`ghcr.io` answers 403 for `scowl-nest-private`, although the repository has Read access. See AF-0015.

## Acceptance criteria

- [x] The `check` workflow reports no test skipped as a private image.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Blocked. Read access is given and GitHub still refuses; the settings page is to be looked at with Stewart.
- 2026-12-30: The settings page lists only ScOWL-Nest under Manage Actions access, so ScOWL-Wisdom was never added. Stewart can add it with Read.
- 2026-12-30: Blocked -> Doing. Criteria at claim: 98a865ed.
- 2026-12-30: Doing -> Done. Stewart gave ScOWL-Wisdom Read access; the check workflow runs all 248 tests, none skipped.
