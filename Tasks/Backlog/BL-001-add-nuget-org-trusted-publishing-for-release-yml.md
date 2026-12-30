---
id: BL-001
title: Add nuget.org trusted publishing for release.yml
priority: High
assignee: Stewart
depends-on: []
touches: [.github/workflows/release.yml]
created: 2026-12-30
completed:
---
# BL-001: Add nuget.org trusted publishing for release.yml

## Goal

nuget.org accepts packages from this repository's release workflow.

## Context

Only the account owner can do this. On nuget.org, account StewartRogers86, Trusted Publishing: add a policy with repository owner StewartScottRogers, repository ScOWL-Nest and workflow file release.yml.

## Acceptance criteria

- [ ] A push of a version tag publishes ScOWLy.Nest.Sqlite and ScOWLy.Nest.DuckDb on nuget.org.

## Notes

## Log

- 2026-12-30: Created.
