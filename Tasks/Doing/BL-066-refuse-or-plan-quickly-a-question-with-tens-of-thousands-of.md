---
id: BL-066
title: Refuse or plan quickly a question with tens of thousands of parts
priority: Normal
assignee: Claude
depends-on: []
touches: [Query]
created: 2027-01-01
completed:
---
# BL-066: Refuse or plan quickly a question with tens of thousands of parts

## Goal

Planning a very large question ends in seconds, or it is refused with a message.

## Context

Seen during BL-058: `explain` with 50,000 `BIND(1 AS ?vN)` clauses had not finished after 300 s, and the MCP server runs one tool at a time.

## Acceptance criteria

- [ ] A test with 50,000 `BIND` clauses gets an answer or a refusal in a time that it states.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 8c69653e.
