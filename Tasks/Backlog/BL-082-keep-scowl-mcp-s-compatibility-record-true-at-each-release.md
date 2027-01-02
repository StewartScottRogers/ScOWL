---
id: BL-082
title: Keep scowl-mcp's compatibility record true at each release
priority: Normal
assignee: claude
depends-on: []
touches: [README.md]
created: 2027-01-01
completed:
---
# BL-082: Keep scowl-mcp's compatibility record true at each release

## Goal

Each release's README.md names the release to go back to and what the release was tried on.

## Context

Rule 4 of ohreallymedia's `Standards/Compatibility.md`. BL-076 wrote the first record by hand. Start at the "Using ScOWL from an AI agent" section of README.md and at `.github/workflows/release.yml`.

## Acceptance criteria

- [ ] A check fails a release whose README.md does not name the release before it as the one to go back to.

## Notes

## Log

- 2027-01-01: Created.
