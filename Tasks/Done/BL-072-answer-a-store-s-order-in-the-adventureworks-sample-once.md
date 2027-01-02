---
id: BL-072
title: Answer a store's order in the AdventureWorks sample once
priority: Normal
assignee: claude
depends-on: []
touches: [Samples/**]
created: 2027-01-01
completed: 2027-01-01
---
# BL-072: Answer a store's order in the AdventureWorks sample once

## Goal

The README's question gives each order of AdventureWorks once, under a name a reader understands.

## Context

Found in BL-010: of 20,362 orders over 100, 3,651 came back twice. A store's `Sales.Customer` row has both `StoreID` and `PersonID` (its contact person), and the sample links both as `aw:buyer`. A person is also named by the last name only. Start at `Samples/AdventureWorks/tables.ttl`.

## Acceptance criteria

- [x] A test with a customer that has both a store and a contact person shows its order answered once.

## Notes

- The sample now has `aw:store` and `aw:person`, both kinds of `aw:buyer`, and `aw:firstName`. The mapping cannot filter rows (`rr:sqlQuery` is refused), so the question picks the name.
- Not run on Microsoft's AdventureWorks: no copy was at hand in this session. The tables and rows are the tests' own.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 381409f4.
- 2027-01-01: Doing -> Done. The README's question answers each order once, with the store's name or the person's full name; a test covers a customer with both.
