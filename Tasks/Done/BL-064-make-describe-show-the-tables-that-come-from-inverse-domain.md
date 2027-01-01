---
id: BL-064
title: Make describe show the tables that come from inverse, domain and range
priority: Normal
assignee: Claude
depends-on: []
touches: [CommandLine/Commands, Ontology, README.md]
created: 2027-01-01
completed: 2027-01-01
---
# BL-064: Make describe show the tables that come from inverse, domain and range

## Goal

`scowl describe` never says that a class or property is not linked when `ask` answers it.

## Context

Found in the review of BL-051.

## Acceptance criteria

- [x] A test: with `owl:inverseOf`, `rdfs:domain` and `rdfs:range`, `describe` names the tables that answer.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: f0bb5237.
- 2027-01-01: Doing -> Done. scowl describe names the tables that come from inverse, equivalent, domain and range statements.
