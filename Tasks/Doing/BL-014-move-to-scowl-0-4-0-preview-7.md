---
id: BL-014
title: Move to ScOWL 0.4.0-preview.7
priority: Normal
assignee: Claude
depends-on: []
touches: [[Tests]]
created: 2027-01-01
completed:
---
# BL-014: Move to ScOWL 0.4.0-preview.7

## Goal

The tests check every ontology with the published ScOWL 0.4.0-preview.7.

## Context

Released on 2027-01-01. `Tests/Directory.Packages.props` still names 0.4.0-preview.5.

## Acceptance criteria

- [ ] `Tests/Directory.Packages.props` names `ScOWLy.ScOWL.Api` 0.4.0-preview.7.
- [ ] `dotnet run check.cs` exits with 0.
- [ ] The `check` workflow on GitHub passes at the commit that moves the version.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: fbcc7aee 4dcba916 6024bd69.
