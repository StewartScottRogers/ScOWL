---
id: BL-126
title: Run the macOS release jobs only for version tags and manual runs
priority: High
assignee: Claude
depends-on: []
touches: [Nest/.github, Nest/AGENTS.md]
created: 2027-01-01
completed: 2027-01-01
---
# BL-126: Run the macOS release jobs only for version tags and manual runs

## Goal

A pull request starts none of the five macOS jobs of `release.yml`, and a version tag or a manual run starts all of them.

## Context

The macOS jobs queue for hours and hold up every pull request. Stewart approved running them only for version tags and
manual runs; the Chief of Staff passed the approval into this session on 2027-01-01.

## Acceptance criteria

- [x] The Release run of this task's pull request has no macOS job, and passes.
- [x] `release.yml` lists the five macOS jobs for every other event.
- [x] AGENTS.md says to run `release.yml` by hand before tagging.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 8562e4de 6d9cdf9a df69bae7.
- 2027-01-01: Doing -> Done. Its pull request ran no macOS job and passed; tags and manual runs list all five
