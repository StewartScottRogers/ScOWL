---
id: BL-109
title: Move to ScOWL 0.4.0-preview.8
priority: Normal
assignee: Claude
depends-on: []
touches: [Wisdom/Tests]
created: 2027-01-01
completed: 2027-01-01
---
# BL-109: Move to ScOWL 0.4.0-preview.8

## Goal

The tests check every ontology with the published ScOWL 0.4.0-preview.8.

## Context

ScOWLy reported the release on 2027-01-01 and asks whether every answer still matches. Preview.8 refuses two things it
answered before (ScOWL #92 and #93).

## Acceptance criteria

- [x] `Tests/Directory.Packages.props` names `ScOWLy.ScOWL.Api` 0.4.0-preview.8.
- [x] `dotnet run check.cs` exits with 0.
- [x] The `check` workflow on GitHub passes at the commit that moves the version.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: e684fc84 4dcba916 6024bd69.
- 2027-01-01: Doing -> Done. Every ontology is tested with ScOWL 0.4.0-preview.8; no checked answer changed (GitHub run 53199378475).
