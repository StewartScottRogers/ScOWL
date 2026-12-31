---
id: BL-040
title: Watch for messages all session, and add the Troubleshooter
priority: High
assignee: Claude
depends-on: []
touches: [CLAUDE.md, .claude/agents, .claude/watch-messages.sh]
created: 2026-12-31
completed:
---
# BL-040: Watch for messages all session, and add the Troubleshooter

## Goal

A session hears of new messages for as long as it lasts, and ScOWL has a Troubleshooter for when it is stuck.

## Context

Stewart approved both on 2026-12-31: "add your Troubleshooter; use the new message watcher and keep the sh Messages/messages.sh sync step in it; sub-agents may sign with their titles and commits may name titles." The Monitor tool that `CLAUDE.md` named stops after 30 minutes.

## Acceptance criteria

- [ ] `.claude/watch-messages.sh` ends and names the message when a new one arrives, and runs `sync` between two looks.
- [ ] `CLAUDE.md` says how to start the watcher and when to start it again, and no longer asks for the Monitor tool.
- [ ] `.claude/agents/troubleshooter.md` describes the ScOWL Troubleshooter, who may not merge, publish or delete.
- [ ] `CLAUDE.md` says who signs with which title, and that commits may name one.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: 2e3b2ef4 25cdc772 6900ff5e 6ab9324e.
