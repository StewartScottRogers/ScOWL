---
id: BL-046
title: Give ScOWL's own areas sub-agents with titles
priority: Normal
assignee: Claude
depends-on: []
touches: [.claude, CLAUDE.md, README.md]
created: 2026-12-31
completed: 2026-12-31
---
# BL-046: Give ScOWL's own areas sub-agents with titles

## Goal

Each real area of ScOWL has a sub-agent that knows it, and checking has its own.

## Context

Stewart asked on 2026-12-31 for sub-agents like those of [Snip](https://github.com/StewartScottRogers/Snip/tree/HEAD/.claude/agents), and the Chief of Staff approved them under the standing delegation. Most of Snip's 22 serve things that ScOWL does not have, such as ports of other tools and planted defects.

## Acceptance criteria

- [x] Every folder with code has exactly one owner among the agents in `.claude/agents`.
- [x] Every agent has a title that begins with "ScOWL", and follows `.claude/job-notes/README.md`.
- [x] The agents that only check have no tool that edits files.
- [x] `CLAUDE.md` lists the titles, and says when to start an agent.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: 5e161a78 1a314463 2d6388a4 67598611.
- 2026-12-31: Doing -> Done. Four engineers own the code, and three checkers and the Troubleshooter help. Each has a title and follows the same rules.
