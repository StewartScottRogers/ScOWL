---
id: BL-068
title: Round a total in a question
priority: Normal
assignee: Claude
depends-on: []
touches: [Query, Databases/Sql, README.md]
created: 2027-01-01
completed:
---
# BL-068: Round a total in a question

## Goal

`(ROUND(SUM(?x)) AS ?y)` is answered.

## Context

Asked by ScOWL-Wisdom: today it says "ScOWL does not support SUM yet". Without it, money totals can differ between databases in their last digits.

## Acceptance criteria

- [ ] Contract tests answer `ROUND` of a `SUM` with the same result on every database.

## Notes

## Log

- 2027-01-01: Created.
