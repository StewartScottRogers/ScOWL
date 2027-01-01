---
id: BL-058
title: Keep the MCP server alive on a malformed message
priority: High
assignee: Claude
depends-on: []
touches: [Hosts/Mcp]
created: 2027-01-01
completed: 2027-01-01
---
# BL-058: Keep the MCP server alive on a malformed message

## Goal

No message can end the MCP server.

## Context

Audit finding AF-0010.

## Acceptance criteria

- [x] A test sends each of the six lines of AF-0010 and then a `ping`, and the `ping` is answered.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: f1e0bf5e.
- 2027-01-01: Doing -> Done. A message that cannot be read now gets an error, and the server goes on.
