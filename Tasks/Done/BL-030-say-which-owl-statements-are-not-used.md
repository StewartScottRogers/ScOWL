---
id: BL-030
title: Say which OWL statements are not used
priority: High
assignee: Claude
depends-on: []
touches: [Ontology, Mapping, Rdf, CommandLine/Commands, Hosts/Mcp]
created: 2026-12-30
completed: 2026-12-30
---
# BL-030: Say which OWL statements are not used

## Goal

ScOWL says which statements of the ontology files can make an answer incomplete, because it does not use them.

## Context

Stewart asked for the three serious audit findings to be fixed on 2026-12-30. This is AF-0003. The README promises that nothing is skipped silently, but `owl:TransitiveProperty`, `owl:equivalentClass`, facts about single things and more are.

## Acceptance criteria

- [x] `scowl check` and `scowl ask` write one warning to standard error for each kind of statement that is not used, with an example and its file. The answer on standard output and the exit code stay as they were.
- [x] The kinds are at least: equivalent, inverse, symmetric and transitive properties, equivalent classes, restrictions, unions, intersections, lists of members, property chains, `owl:sameAs`, `rdfs:domain` and `rdfs:range` that name a class nothing else puts the things in, and facts about single things.
- [x] The sample in `Samples/AdventureWorks` gives no warning.
- [x] An agent that uses `scowl-mcp` sees the warnings.
- [x] The README says which OWL statements are used, and what happens with the others.
- [x] AF-0003 is `accepted` and names this task.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: fdc80070 44e2e906 b63d27ec fb43b37b b7c88ea8 cc86c7db.
- 2026-12-30: Doing -> Done. ask, check and describe warn about every kind of OWL statement that ScOWL does not use, with an example and its place, and an agent sees it too.
