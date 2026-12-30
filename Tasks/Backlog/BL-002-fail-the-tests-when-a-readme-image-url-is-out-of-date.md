---
id: BL-002
title: Fail the tests when a README image URL is out of date
priority: Normal
assignee: Claude
depends-on: []
touches: [Tool, README.md]
created: 2026-12-30
completed:
---
# BL-002: Fail the tests when a README image URL is out of date

## Goal

A test fails when an image URL in README.md no longer matches what would be published.

## Context

A tag ends in a fingerprint of the data and the build, so the list under Image URLs goes out of date when they change.

## Acceptance criteria

- [ ] A unit test fails when the fingerprint in a listed URL differs from the one the program computes.

## Notes

## Log

- 2026-12-30: Created.
