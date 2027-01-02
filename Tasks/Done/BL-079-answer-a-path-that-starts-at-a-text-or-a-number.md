---
id: BL-079
title: Answer a ^ path that starts at a text or a number
priority: Normal
assignee: Claude
depends-on: []
touches: [Query]
created: 2027-01-01
completed: 2027-01-02
---
# BL-079: Answer a ^ path that starts at a text or a number

## Goal

A path that turns round, such as `"Bell" ^ex:name ?x`, is answered as `?x ex:name "Bell"`.

## Context

Reported by ScOWLy (message 20270101T223821Z) on 0.4.0-preview.8 with SQLite: the question is refused with "a statement cannot be about a text or a number". In SPARQL 1.1 an inverse path swaps subject and object. Start where `SparqlParser` reads patterns and paths.

## Acceptance criteria

- [x] Tests answer `"Bell" ^ex:name ?x` as `?x ex:name "Bell"`, also for a number and inside a sequence or an alternative path.
- [x] A statement that is really about a text or a number, such as `"Bell" ex:name ?x`, is still refused, with a test.

## Notes

- A statement may start at a text or a number when every way along its path begins with a turned property. `"Bell" (ex:name | ^ex:name) ?x` is still refused.

## Log

- 2027-01-01: Created.
- 2027-01-02: Backlog -> Doing. Claimed. Criteria at claim: 14fd94df e74439ce.
- 2027-01-02: Doing -> Done. A ^ path from a text or a number is answered.
