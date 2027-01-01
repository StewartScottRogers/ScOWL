---
id: BL-062
title: Say what is wrong with an MCP tool argument
priority: Normal
assignee: Claude
depends-on: []
touches: [Hosts/Mcp]
created: 2027-01-01
completed: 2027-01-01
---
# BL-062: Say what is wrong with an MCP tool argument

## Goal

An MCP tool says which argument has the wrong type or is not known.

## Context

Seen by the Gap Analyst: `"query": 5` answers "'query' is missing", and unknown arguments are ignored.

## Acceptance criteria

- [x] A test shows a message that names the type that was expected.
- [x] A test shows that an unknown argument is refused by name.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 3af8801b 0e739adb.
- 2027-01-01: Doing -> Done. An MCP tool now names an unknown argument and the type that it expected.
