---
id: BL-105
title: List every word of AdventureWorks and Wide World Importers
priority: Normal
assignee: Claude
depends-on: []
touches: [Wisdom/Ontologies/adventureworks, Wisdom/Ontologies/wideworldimporters, Wisdom/check.cs]
created: 2027-01-01
completed: 2027-01-01
---
# BL-105: List every word of AdventureWorks and Wide World Importers

## Goal

An agent finds every class and property of each ontology in its `README.md` or `words.md`, without reading the `.ttl` files.

## Context

The READMEs of AdventureWorks and Wide World Importers name only the main words: they leave out 174 of 231 and 101 of 145.

## Acceptance criteria

- [x] `Ontologies/adventureworks/words.md` and `Ontologies/wideworldimporters/words.md` name every word the README does not, and each README points to its list.
- [x] `dotnet run check.cs` fails when a word of any ontology is named in neither file.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: efb3494a f6ebeef5.
- 2027-01-01: Doing -> Done. Done; the check passed on GitHub (run 53126189748).
