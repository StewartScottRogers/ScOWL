---
id: BL-103
title: Ask what no question asks yet of AdventureWorks, Wide World Importers and airline
priority: Normal
assignee: Claude
depends-on: []
touches: [Wisdom/Ontologies/adventureworks, Wisdom/Ontologies/wideworldimporters, Wisdom/Ontologies/airline]
created: 2027-01-01
completed: 2027-01-01
---
# BL-103: Ask what no question asks yet of AdventureWorks, Wide World Importers and airline

## Goal

Checked questions cover exchange rates and tax in AdventureWorks, transactions in Wide World Importers and delays in airline.

## Context

The gap pass of 2027-01-01 found that no question asks about these.

## Acceptance criteria

- [x] Each of the four subjects has at least one question whose answer was worked out with plain SQL.
- [x] The `check` workflow passes on every database these ontologies list.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: db2d6efa 0daf045f.
- 2027-01-01: Doing -> Done. The new questions pass on GitHub (run 53117852017).
