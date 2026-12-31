---
id: BL-042
title: Pin the actions of the release to exact versions
priority: High
assignee: Claude
depends-on: []
touches: [.github/workflows/release.yml]
created: 2026-12-31
completed: 2026-12-31
---
# BL-042: Pin the actions of the release to exact versions

## Goal

A release runs only code that nobody can change unseen.

## Context

Audit finding AF-0006. `release.yml` may publish on nuget.org, and named its actions by a tag that their owners can move. Picked on 2026-12-31, when Stewart asked for waiting work to be done.

## Acceptance criteria

- [x] Every `uses:` in `release.yml` names a full commit, with its version in a comment.
- [x] The `Release` workflow passes for the pull request.
- [x] AF-0006 is closed.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: 5ae6670e 9bca3168 18d9e469.
- 2026-12-31: Doing -> Done. The release runs only code that is named by its full commit. The Release workflow passed for pull request 65 with it.
