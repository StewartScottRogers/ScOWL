---
id: BL-060
title: Stop a cancelled MCP call wherever it is
priority: Normal
assignee: Claude
depends-on: []
touches: [Hosts/Mcp, CommandLine, Databases]
created: 2027-01-01
completed: 2027-01-01
---
# BL-060: Stop a cancelled MCP call wherever it is

## Goal

A cancelled MCP call stops, whatever it is doing.

## Context

Audit findings AF-0012 and AF-0013. Gap GF-0017 is near it.

## Acceptance criteria

- [x] A test shows that a call cancelled before its turn does not start its command.
- [x] A test with a silent stand-in server shows that a cancelled `ask`, `coverage` and `draft` end, before and after signing in.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: ef18267e 181a1cce.
- 2027-01-01: Doing -> Done. A cancelled MCP call stops while it waits, connects, signs in or reads the tables.
