---
id: BL-070
title: Refuse a SELECT name in HAVING, as SPARQL 1.1 does
priority: Low
assignee: claude
depends-on: []
touches: [Query/**]
created: 2027-01-01
completed: 2027-01-01
---
# BL-070: Refuse a SELECT name in HAVING, as SPARQL 1.1 does

## Goal

ScOWL refuses a question whose HAVING uses a name that SELECT gives, and says to write the calculation again.

## Context

Reported by ScOWLy. SPARQL 1.1 applies HAVING before SELECT names its results, so another engine answers such a question differently. Start at `ReadHaving` in `Query/ScOWL.Query.UnitLibrary/SparqlParser.cs`.

## Acceptance criteria

- [x] A test asks with `HAVING (?n = 2)`, where SELECT names `?n`, and gets a refusal that says why.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 044ccf4b.
- 2027-01-01: Doing -> Done. HAVING refuses a name that SELECT gives, and says to write the calculation again.
