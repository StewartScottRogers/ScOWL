---
id: BL-048
title: Keep an MCP tool's warnings apart from its answer
priority: High
assignee: Claude
depends-on: []
touches: [Hosts/Mcp]
created: 2026-12-31
completed:
---
# BL-048: Keep an MCP tool's warnings apart from its answer

## Goal

The Turtle that the MCP tool `draft` answers can be saved as it is, also when there are warnings.

## Context

ScOWLy reported on 2026-12-31 that `scowl-mcp` puts the warnings of `draft` in the same text block as the Turtle, so that the saved text does not parse. `McpServer.CallTool` joins the output and the error output.

## Acceptance criteria

- [ ] When a tool succeeds, the first text block holds only its output, and its warnings are in a second block. A test shows both.
- [ ] A tool that fails still says why.
- [ ] The README of `scowl-mcp` says where the warnings are.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: 3713cd70 3e14cf47 73d3700b.
