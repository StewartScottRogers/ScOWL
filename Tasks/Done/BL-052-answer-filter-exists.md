---
id: BL-052
title: Answer FILTER EXISTS
priority: High
assignee: Claude
depends-on: []
touches: [Query]
created: 2027-01-01
completed: 2027-01-01
---
# BL-052: Answer FILTER EXISTS

## Goal

`FILTER EXISTS` is answered.

## Context

Gap GF-0003. `FILTER NOT EXISTS` works already.

## Acceptance criteria

- [x] Tests answer `FILTER EXISTS`, alone and with `!`, `&&` and `||`, or refuse the combination by name.
- [x] `RandomQuestionTests` asks it.
- [x] The README says what now works.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 05636b1a 317e547a bb1bf696.
- 2027-01-01: Doing -> Done. FILTER EXISTS is answered, and NOT EXISTS forms that could answer wrongly are refused.
