---
id: BL-044
title: Let the MCP server stop a question
priority: Normal
assignee: Claude
depends-on: [BL-045]
touches: [Hosts/Mcp]
created: 2026-12-31
completed:
---
# BL-044: Let the MCP server stop a question

## Goal

An agent can cancel a question, and the MCP server answers while one runs.

## Context

Audit finding AF-0004. `McpServer.cs` passes `CancellationToken.None` to the command, and reads the next message only when the question is done. Picked on 2026-12-31, when Stewart asked for waiting work to be done.

## Acceptance criteria

- [ ] After `notifications/cancelled`, the question stops and gets no answer, as the protocol says.
- [ ] A `ping` is answered while a question runs.
- [ ] A test shows both, and fails without the change.
- [ ] AF-0004 is closed.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: ac740387 d62d58c0 51a72961 0b8b0755.
- 2026-12-31: Doing -> Backlog. No database can stop a question that waits, so BL-045 comes first.
