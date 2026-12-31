---
id: BL-029
title: Find a thing only by its own IRI
priority: High
assignee: Claude
depends-on: []
touches: [Query/ScOWL.Query.UnitLibrary/TermComparison.cs, Databases]
created: 2026-12-30
completed: 2026-12-30
---
# BL-029: Find a thing only by its own IRI

## Goal

A question about an IRI finds only the thing that has exactly this IRI.

## Context

Stewart asked for the three serious audit findings to be fixed on 2026-12-30. This is AF-0002. The database compares the key with the text from the IRI in its own way: to SQLite and SQL Server, `01` is `1`, and to SQL Server and MySQL, `DBO` is `dbo`. SQL Server also stops with an error when the key is a number and the IRI ends in letters.

## Acceptance criteria

- [x] A test in `ProviderContractTests` finds nothing for `01`, `1.0`, `1e0`, `+1`, `1` with a space after it and `abc` beside a key that is a whole number, and one row for `1`. It passes on all eight databases.
- [x] The same test finds a key that is a text only when capitals and small letters are the same and no space is added at its end.
- [x] `!=` with an IRI finds exactly the other things.
- [x] A comparison of two values, not of IRIs, still follows the rules of the database, as the README says.
- [x] AF-0002 is `accepted` and names this task.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 5b4795ef b7f60256 a27eea44 0ca5b87c 4147b769.
- 2026-12-30: Doing -> Done. An IRI finds only the thing whose IRI is written exactly so, on all eight databases, and a key that cannot be a number is no error in SQL Server.
