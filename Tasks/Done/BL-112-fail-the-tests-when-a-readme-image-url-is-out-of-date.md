---
id: BL-112
title: Fail the tests when a README image URL is out of date
priority: Normal
assignee: Claude
depends-on: []
touches: [Nest/Tool, Nest/README.md]
created: 2026-12-30
completed: 2026-12-31
---
# BL-112: Fail the tests when a README image URL is out of date

## Goal

A test fails when an image URL in README.md no longer matches what would be published.

## Context

A tag ends in a fingerprint of the data and the build, so the list under Image URLs goes out of date when they change.

## Acceptance criteria

- [x] A unit test fails when the fingerprint in a listed URL differs from the one the program computes.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-31: Backlog -> Doing. Writing the test Criteria at claim: 507c461e.
- 2026-12-31: Doing -> Done. A unit test compares every public image URL in README.md with the one the program computes; checked that a wrong one fails
