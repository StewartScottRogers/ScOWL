---
id: BL-020
title: Ask what no question asks yet of AdventureWorks, Wide World Importers and airline
priority: Normal
assignee: Claude
depends-on: []
touches: [[Ontologies/adventureworks, Ontologies/wideworldimporters, Ontologies/airline]]
created: 2027-01-01
completed:
---
# BL-020: Ask what no question asks yet of AdventureWorks, Wide World Importers and airline

## Goal

Checked questions cover exchange rates and tax in AdventureWorks, transactions in Wide World Importers and delays in airline.

## Context

The gap pass of 2027-01-01 found that no question asks about these.

## Acceptance criteria

- [ ] Each of the four subjects has at least one question whose answer was worked out with plain SQL.
- [ ] The `check` workflow passes on every database these ontologies list.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: db2d6efa 0daf045f.
