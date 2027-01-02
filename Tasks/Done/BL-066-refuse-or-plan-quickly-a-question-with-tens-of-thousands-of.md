---
id: BL-066
title: Refuse or plan quickly a question with tens of thousands of parts
priority: Normal
assignee: Claude
depends-on: []
touches: [Query]
created: 2027-01-01
completed: 2027-01-02
---
# BL-066: Refuse or plan quickly a question with tens of thousands of parts

## Goal

Planning a very large question ends in seconds, or it is refused with a message.

## Context

Seen during BL-058: `explain` with 50,000 `BIND(1 AS ?vN)` clauses had not finished after 300 s, and the MCP server runs one tool at a time.

## Acceptance criteria

- [x] A test with 50,000 `BIND` clauses gets an answer or a refusal in a time that it states.

## Notes

- Parked on 2027-01-01 for the merge of ScOWL-Wisdom and ScOWL-Nest (ScOWLy, message 20270102T051402Z). The limit of 2,000 parts and its test are on this branch, and all tests and the format check passed. Left: say the limit in README.md, tick the criterion, move to Done, mark #116 ready.

- The refusal comes while the question is read. The test allows 10 seconds.
- Finished on 2027-01-02, while ScOWL-Nest parked (ScOWLy, 20270102T070618Z).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 8c69653e.
- 2027-01-02: Doing -> Done. A question with more than 2,000 parts is refused while it is read; a test with 50,000 BINDs is refused within 10 seconds.
