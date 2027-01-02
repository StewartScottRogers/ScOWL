---
id: BL-018
title: Bring the SessionStart hook up to the compatibility standard
priority: Normal
assignee: Claude
depends-on: []
touches: [.claude/settings.json, Messages]
created: 2027-01-01
completed:
---
# BL-018: Bring the SessionStart hook up to the compatibility standard

## Goal

The SessionStart hook meets ohreallymedia's compatibility standard: it never takes Claude Code down, and says when it is off line.

## Context

Stewart approved the standard on 2027-01-01 (`Standards/Compatibility.md` in ohreallymedia, commit 4c9629c). Our one tool that
plugs into a host is the SessionStart hook in `.claude/settings.json`, which runs `Messages/messages.sh sync`. It has a time
limit and cannot fail the start. It lacks: a message when it is off line (rule 1), turning itself off after three failures and
a switch outside Claude Code (3), a record of the releases it was tested on (4), and fault tests (6). `Messages/` is the same
in every repository, so change it with them, after the shared test kit of AgentJig.Claude exists.

## Acceptance criteria

- [ ] With `messages.sh` missing, or hanging, Claude Code starts and is told that the sync is off line and why.
- [ ] After three failures in a row the sync stays off, and a documented switch outside Claude Code turns it off.
- [ ] A test injects a missing script, a crash and a hang.
- [ ] The releases of Claude Code that it was tested on are written down.

## Notes

The off switch of rule 3 is the file `%LOCALAPPDATA%\darkfactory\tools-off` (without LOCALAPPDATA, `~/.local/share/darkfactory/tools-off`), which every tool reads (ohreallymedia, 2027-01-01).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 1a22c188 f4e71cb4 e0bbe2a3 abf4a5bd.
