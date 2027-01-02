---
id: BL-095
title: Test the AdventureWorks ontology on PostgreSQL
priority: Normal
assignee: Claude
depends-on: []
touches: [Wisdom/Ontologies/adventureworks, Wisdom/Tests/AdventureWorks.Postgres]
created: 2026-12-31
completed: 2026-12-31
---
# BL-095: Test the AdventureWorks ontology on PostgreSQL

## Goal

The AdventureWorks ontology is tested on PostgreSQL as well as on SQL Server.

## Context

GF-0020, accepted on 2026-12-31. `Docs/Adding.md` says how a test project is made.

## Acceptance criteria

- [x] `Ontologies/adventureworks/database.txt` lists `postgres/adventureworks`.
- [x] `dotnet test --project Tests/AdventureWorks.Postgres/AdventureWorks.Postgres.csproj` with `SCOWL_WISDOM_DOCKER=postgres` passes, none skipped.
- [x] The same ontology still passes on SQL Server.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: c76d9690 e4158ce5 955f904c.
- 2026-12-31: Doing -> Done. AdventureWorks is tested on PostgreSQL and SQL Server; GitHub run 53095527770 passed.
