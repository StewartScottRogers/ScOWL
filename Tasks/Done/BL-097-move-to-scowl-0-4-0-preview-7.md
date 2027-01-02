---
id: BL-097
title: Move to ScOWL 0.4.0-preview.7
priority: Normal
assignee: Claude
depends-on: []
touches: [Wisdom/Tests]
created: 2027-01-01
completed: 2027-01-01
---
# BL-097: Move to ScOWL 0.4.0-preview.7

## Goal

The tests check every ontology with the published ScOWL 0.4.0-preview.7.

## Context

Released on 2027-01-01. `Tests/Directory.Packages.props` still names 0.4.0-preview.5.

## Acceptance criteria

- [x] `Tests/Directory.Packages.props` names `ScOWLy.ScOWL.Api` 0.4.0-preview.7.
- [x] `dotnet run check.cs` exits with 0.
- [x] The `check` workflow on GitHub passes at the commit that moves the version.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: fbcc7aee 4dcba916 6024bd69.
- 2027-01-01: Doing -> Done. Every ontology is tested with ScOWL 0.4.0-preview.7; no checked answer changed (GitHub run 53108914694).
