---
id: BL-012
title: Test the AdventureWorks ontology on PostgreSQL
priority: Normal
assignee: Claude
depends-on: []
touches: [Ontologies/adventureworks, Tests/AdventureWorks.Postgres]
created: 2026-12-31
completed:
---
# BL-012: Test the AdventureWorks ontology on PostgreSQL

## Goal

The AdventureWorks ontology is tested on PostgreSQL as well as on SQL Server.

## Context

GF-0003, accepted on 2026-12-31. `Docs/Adding.md` says how a test project is made.

## Acceptance criteria

- [ ] `Ontologies/adventureworks/database.txt` lists `postgres/adventureworks`.
- [ ] `dotnet test --project Tests/AdventureWorks.Postgres/AdventureWorks.Postgres.csproj` with `SCOWL_WISDOM_DOCKER=postgres` passes, none skipped.
- [ ] The same ontology still passes on SQL Server.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: c76d9690 e4158ce5 955f904c.
