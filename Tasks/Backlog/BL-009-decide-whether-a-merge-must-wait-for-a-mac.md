---
id: BL-009
title: Decide whether a merge must wait for a Mac
priority: Normal
assignee: Stewart
depends-on: []
touches: [.github/workflows]
created: 2026-12-28
completed:
---
# BL-009: Decide whether a merge must wait for a Mac

## Goal

Work does not stand still when GitHub has no free Mac, or it is accepted that it does.

## Context

The macOS check must pass before a merge. On 2026-12-28 GitHub had no Mac for hours, and version 0.3.0 waited from about 08:20 to 13:46. The choice is to keep the rule, or to run the macOS check after the merge.

## Acceptance criteria

- [ ] Stewart has chosen, and the ruleset and the README agree with the choice.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-29: Stewart chose to keep the rule: a merge waits for the macOS check. The ruleset already requires it, and the README agrees. Still to do: move this task to Done, which the script does not let Claude do.
