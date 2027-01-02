---
id: BL-120
title: Add the Troubleshooter and watch for messages all session
priority: Normal
assignee: Claude
depends-on: []
touches: [Nest/.claude/agents, Nest/AGENTS.md]
created: 2026-12-31
completed: 2026-12-31
---
# BL-120: Add the Troubleshooter and watch for messages all session

## Goal

The repository has a Troubleshooter sub-agent, and AGENTS.md says how to watch for messages all session and how to sign.

## Context

Stewart approved on 2026-12-31: the Troubleshooter, the new message watcher with its sync step, and titles on signatures and commits. ohreallymedia asked for the first two.

## Acceptance criteria

- [x] `.claude/agents/scowl-nest-troubleshooter.md` defines the sub-agent, and `ScOWL-Nest.slnx` lists it.
- [x] AGENTS.md gives the watcher to run in the background, with `sh Messages/messages.sh sync` in it, and no backup timer.
- [x] AGENTS.md says to sign with the title and that commits may name it.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: 71cfddb2 088de3ff 6efd87ed.
- 2026-12-31: Doing -> Done. The sub-agent file exists and AGENTS.md gives the watcher and the signing rule
