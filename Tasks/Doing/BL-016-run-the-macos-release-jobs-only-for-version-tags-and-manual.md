---
id: BL-016
title: Run the macOS release jobs only for version tags and manual runs
priority: High
assignee: Claude
depends-on: []
touches: [.github, AGENTS.md]
created: 2027-01-01
completed:
---
# BL-016: Run the macOS release jobs only for version tags and manual runs

## Goal

A pull request starts none of the five macOS jobs of `release.yml`, and a version tag or a manual run starts all of them.

## Context

The macOS jobs queue for hours and hold up every pull request. Stewart approved running them only for version tags and
manual runs; the Chief of Staff passed the approval into this session on 2027-01-01.

## Acceptance criteria

- [ ] The Release run of this task's pull request has no macOS job, and passes.
- [ ] `release.yml` lists the five macOS jobs for every other event.
- [ ] AGENTS.md says to run `release.yml` by hand before tagging.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 8562e4de 6d9cdf9a df69bae7.
