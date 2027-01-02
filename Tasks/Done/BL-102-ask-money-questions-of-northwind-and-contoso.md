---
id: BL-102
title: Ask money questions of Northwind and Contoso
priority: Normal
assignee: Claude
depends-on: []
touches: [Wisdom/Ontologies/northwind, Wisdom/Ontologies/contoso]
created: 2027-01-01
completed: 2027-01-01
---
# BL-102: Ask money questions of Northwind and Contoso

## Goal

Checked questions show how to work out money in Northwind and Contoso, and who reports to whom in Northwind.

## Context

The gap pass of 2027-01-01: no question used `priceAsked`, `discount`, `netPrice`, `rateToOrderCurrency` or `reportsTo`.

## Acceptance criteria

- [x] Each of these words is used by a question whose answer was worked out with plain SQL.
- [x] Both READMEs say that ScOWL cannot round a total.
- [x] The `check` workflow passes on every database.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 50c8c216 c854618d 2299d0c3.
- 2027-01-01: Doing -> Done. The new questions pass on GitHub (run 53117852017).
