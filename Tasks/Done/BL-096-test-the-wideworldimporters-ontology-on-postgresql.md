---
id: BL-096
title: Test the WideWorldImporters ontology on PostgreSQL
priority: Normal
assignee: Claude
depends-on: []
touches: [Wisdom/Ontologies/wideworldimporters, Wisdom/Tests/WideWorldImporters.Postgres]
created: 2026-12-31
completed: 2026-12-31
---
# BL-096: Test the WideWorldImporters ontology on PostgreSQL

## Goal

The WideWorldImporters ontology is tested on PostgreSQL as well as on SQL Server.

## Context

GF-0020, accepted on 2026-12-31. `Docs/Adding.md` says how a test project is made.

## Acceptance criteria

- [x] `Ontologies/wideworldimporters/database.txt` lists `postgres/wideworldimporters`.
- [x] `dotnet test --project Tests/WideWorldImporters.Postgres/WideWorldImporters.Postgres.csproj` with `SCOWL_WISDOM_DOCKER=postgres` passes, none skipped.
- [x] The same ontology still passes on SQL Server.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: dc0b86fa fc4d63d0 955f904c.
- 2026-12-31: Doing -> Done. WideWorldImporters is tested on PostgreSQL and SQL Server; GitHub run 53095527770 passed.
