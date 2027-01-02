---
id: BL-122
title: Say what airline and Sakila leave out
priority: Normal
assignee: Claude
depends-on: []
touches: [Nest/Datasets, Nest/AGENTS.md]
created: 2027-01-01
completed: 2027-01-01
---
# BL-122: Say what airline and Sakila leave out

## Goal

`describe` says that the airline views are PostgreSQL only, and which Sakila address columns are blank.

## Context

ScOWL-Wisdom reported both on 2027-01-01, through ScOWLy. The PostgreSQL dump defines three views. In `sqlite/sakila`,
`district` and `phone` hold one space in all 603 rows, and `address2` is NULL in all of them.

## Acceptance criteria

- [x] `Datasets/airline/dataset.json` names the three views in the `differences` of the seven other engines.
- [x] `Datasets/sakila/dataset.json` names the blank address columns.
- [x] The unit tests pass.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: e2abdb40 3c5a6507 792bfc66.
- 2027-01-01: Doing -> Done. describe says the airline views are PostgreSQL only and that Sakila's address columns are blank
