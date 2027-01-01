---
id: BL-023
title: Add street addresses and postal codes to the four small ontologies
priority: Normal
assignee: Claude
depends-on: []
touches: [[Ontologies/chinook, Ontologies/northwind, Ontologies/sakila, Ontologies/contoso]]
created: 2027-01-01
completed:
---
# BL-023: Add street addresses and postal codes to the four small ontologies

## Goal

Chinook, Northwind, Sakila and Contoso can be asked for street addresses and postal codes.

## Context

`scowl coverage` on 2027-01-01 showed that these were the columns people would ask about that no link used. The two large ontologies already have them. The READMEs said they were left out, without a reason. Fax numbers, audit columns, keys and passwords stay out. The three large ontologies need nothing: what they leave out is on purpose or empty.

## Acceptance criteria

- [ ] Each of the four has words for street and postal code, and a question that uses them, answered with plain SQL.
- [ ] The `check` workflow passes on every database these ontologies list.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: f83e45f6 0daf045f.
