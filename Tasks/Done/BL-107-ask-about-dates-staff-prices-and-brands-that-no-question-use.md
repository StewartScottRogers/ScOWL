---
id: BL-107
title: Ask about dates, staff, prices and brands that no question uses
priority: Normal
assignee: Claude
depends-on: []
touches: [Wisdom/Ontologies/chinook, Wisdom/Ontologies/northwind, Wisdom/Ontologies/sakila, Wisdom/Ontologies/contoso]
created: 2027-01-01
completed: 2027-01-01
---
# BL-107: Ask about dates, staff, prices and brands that no question uses

## Goal

Checked questions show how to ask about dates, staff, prices, brands and exchange rates in the four small ontologies.

## Context

Proposal 3 to ScOWLy, which said to go ahead: words that no question used, such as `helpedBy`, `invoiceDate`, `takenBy`, `handledBy`, `worksIn`, `brand` and `rate`.

## Acceptance criteria

- [x] Each of these words is used by a question whose answer was worked out with plain SQL.
- [x] The `check` workflow passes on every database these ontologies list.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 50c8c216 0daf045f.
- 2027-01-01: Doing -> Done. The new questions pass on every listed database (GitHub run 53135539952).
