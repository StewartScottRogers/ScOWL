---
id: BL-053
title: Answer a SELECT inside a question
priority: High
assignee: Claude
depends-on: []
touches: [Query]
created: 2027-01-01
completed: 2027-01-01
---
# BL-053: Answer a SELECT inside a question

## Goal

A `SELECT` inside a question is answered.

## Context

Gap GF-0003. Without it nobody can ask for something about a total.

## Acceptance criteria

- [x] Tests answer an inner `SELECT` with `GROUP BY`, and the customers who order more than the average.
- [x] What is not supported inside it is refused by name.
- [x] The README says what now works.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: a67037b8 6a5ece23 bb1bf696.
- 2027-01-01: Doing -> Done. A SELECT inside braces is answered, also with GROUP BY and nested, and what ScOWL cannot answer exactly inside or around it is refused by name.
