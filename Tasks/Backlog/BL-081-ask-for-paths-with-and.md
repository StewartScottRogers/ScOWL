---
id: BL-081
title: Ask for paths with + and *
priority: Normal
assignee: Claude
depends-on: []
touches: [Query, Databases]
created: 2027-01-01
completed:
---
# BL-081: Ask for paths with + and *

## Goal

A question can follow a property any number of times, as in everybody under a manager.

## Context

The rest of gap GF-0002: BL-054 did `/`, `^` and `|`. Asked for again by ScOWL-Wisdom with 0.4.0-preview.8 (through ScOWLy, 2027-01-02), as a question that agents will write. A database needs a recursive query for it, and data with a circle must still end. Start at `Query/ScOWL.Query.UnitLibrary/PropertyPath.cs`.

## Acceptance criteria

- [ ] `?x ex:parent+ ?y` and `?x ex:parent* ?y` give what SPARQL gives, also for data with a circle, with tests in `Databases/ProviderContractTests.cs` that every database passes or answers with a refusal that says so.
- [ ] The README says what can be written.

## Notes

## Log

- 2027-01-01: Created.
