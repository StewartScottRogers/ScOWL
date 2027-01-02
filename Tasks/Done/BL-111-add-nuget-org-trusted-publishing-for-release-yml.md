---
id: BL-111
title: Add nuget.org trusted publishing for release.yml
priority: High
assignee: Claude
depends-on: []
touches: [Nest/.github/workflows/release.yml]
created: 2026-12-30
completed: 2026-12-31
---
# BL-111: Add nuget.org trusted publishing for release.yml

## Goal

nuget.org accepts packages from this repository's release workflow.

## Context

Only the account owner can do this. On nuget.org, account StewartRogers86, Trusted Publishing: add a policy with repository owner StewartScottRogers, repository ScOWL-Nest and workflow file release.yml.

## Acceptance criteria

- [x] A push of a version tag publishes ScOWLy.Nest.Sqlite and ScOWLy.Nest.DuckDb on nuget.org.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-31: Backlog -> Doing. Stewart said to close it, so Claude takes it over Criteria at claim: ae310bf1.
- 2026-12-31: Doing -> Done. nuget.org lists 0.1.0-preview.2 of both packages, published by release.yml from the version tag
