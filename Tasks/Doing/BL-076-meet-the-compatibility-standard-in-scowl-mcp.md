---
id: BL-076
title: Meet the compatibility standard in scowl-mcp
priority: Normal
assignee: claude
depends-on: []
touches: [Hosts/Mcp/**]
created: 2027-01-01
completed:
---
# BL-076: Meet the compatibility standard in scowl-mcp

## Goal

`scowl-mcp` meets `Standards/Compatibility.md` of ohreallymedia: it may go off line, and never takes its host down.

## Context

Stewart, 2027-01-01, in the Chief of Staff's session: "approve the compatibility standard" (ohreallymedia commit 4c9629c). The standard's rules 1 to 6 apply to this server; rule 7 and the shared test kit are built elsewhere. Start at `Hosts/Mcp`. BL-063 (a time limit for a question) is part of rule 3.

## Acceptance criteria

- [ ] A test shows that a server whose ontology or database cannot be opened still answers the host, and says what is off line and why.
- [ ] Every tool call has a time limit, with a test.
- [ ] A test injects a fault into a tool (a crash and a hang), and the server still answers the next call.
- [ ] README.md names the hosts and protocol versions a release was tried on, and how to go back to the release before with one command.

## Notes

- 2027-01-01: Point 3 of the standard names the off switch, which every tool reads: the file `%LOCALAPPDATA%\darkfactory\tools-off` (without LOCALAPPDATA, `~/.local/share/darkfactory/tools-off`). Broadcast 20270101T191722Z from ohreallymedia.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 0fa2fee2 a9277ed4 8469ea59 43b0a44f.
