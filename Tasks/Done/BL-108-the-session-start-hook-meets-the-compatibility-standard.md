---
id: BL-108
title: The session-start hook meets the compatibility standard
priority: Normal
assignee: Claude
depends-on: []
touches: [Wisdom/.claude/settings.json, Wisdom/Messages]
created: 2027-01-01
completed: 2027-01-01
---
# BL-108: The session-start hook meets the compatibility standard

## Goal

The one thing of ours that plugs into a host, the `SessionStart` hook in `.claude/settings.json`, meets the
[compatibility standard](https://github.com/StewartScottRogers/ohreallymedia/blob/main/Standards/Compatibility.md).

## Context

Stewart approved the standard on 2027-01-01 ("approve the compatibility standard"). This repository has no plugin, mod,
MCP server or herdr plugin of its own. The hook runs `Messages/messages.sh sync`, which is the same file in every
repository, so the change is made once for all of them, with the shared test kit to be built in AgentJig.Claude.

What the hook has now: a time limit (60 s), a limit on the fetch, it never fails the host (`|| true`), and a message
when GitHub is not reached or the checkout is not updated. What it lacks: one switch outside the host that turns our
tools off, turning itself off after three failures, a record of the Claude Code releases it was tested on, and tests
that inject faults. Holding back host updates in the start script is built once and shared; the script is not changed here.

## Acceptance criteria

- [x] With the shared switch set, the hook does nothing and the session starts.
- [x] After three failures in a row the hook stops trying and says so, until it is reset or the tool or host changes.
- [x] The shared test kit passes the hook, and a test here runs it with a missing `sh`, a missing script, a hang and a failing
  fetch: the session starts each time. (The kit itself injects no missing `sh` and no failing fetch.)
- [x] A file in the repository names the Claude Code releases the hook was tested on.

## Notes

- The shared switch is the file `%LOCALAPPDATA%\darkfactory\tools-off`, or `~/.local/share/darkfactory/tools-off`
  without `LOCALAPPDATA` (point 3 of the standard; Chief of Staff, 2027-01-01).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Blocked. Waits for the shared test kit (AgentJig.Claude, when Stewart directs it) and one change to the shared Messages files.
- 2027-01-01: Blocked -> Backlog. The shared kit exists (AgentJig.Claude, hooks/session-sync) and wraps the hook with no change to the Messages files.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 47133ad2 2a792d7a 68e8eeed 9a173e78.
- 2027-01-01: Doing -> Blocked. Pull request #3 is ready but not to be merged: whether AgentJig.Claude's Apache 2.0 files may be copied here is a licence question, which is Stewart's. Sent up by the ScOWLy Cookbook Author, 2027-01-01.
- 2027-01-01: Blocked -> Backlog. Stewart allowed the Apache 2.0 files beside our MIT code, with the licence text (2027-01-01); pull request #3 is merged.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 47133ad2 2a792d7a 68e8eeed 9a173e78.
- 2027-01-01: Doing -> Done. The session-start hook runs behind the compatibility front door; the kit and four fault tests pass (GitHub run 53238009858, pull request #3).
