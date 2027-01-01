---
id: BL-061
title: Stop the question on Ctrl+C and when the MCP input closes
priority: High
assignee: Claude
depends-on: []
touches: [Hosts, CommandLine]
created: 2027-01-01
completed: 2027-01-01
---
# BL-061: Stop the question on Ctrl+C and when the MCP input closes

## Goal

Ctrl+C on the command line and closing the input of the MCP server stop the question in the database.

## Context

Audit finding AF-0014 and gap GF-0014.

## Acceptance criteria

- [x] A test closes the input of the MCP server during a question, and the server ends.
- [x] A test shows that Ctrl+C cancels the question of `scowl ask`.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: d6d866f5 6596f1e5.
- 2027-01-01: Doing -> Done. Ctrl+C on scowl and closing the input of scowl-mcp now stop the question.
