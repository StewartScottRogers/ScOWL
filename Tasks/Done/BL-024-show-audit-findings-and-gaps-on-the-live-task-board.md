---
id: BL-024
title: Show audit findings and gaps on the live task board
priority: High
assignee: Claude
depends-on: []
touches: [.github/board/site, Audit, Gap]
created: 2026-12-30
completed: 2026-12-30
---
# BL-024: Show audit findings and gaps on the live task board

## Goal

The live task board has an Audit tab and a Gaps tab, like the board of Curl.

## Context

Stewart asked for it on 2026-12-30. Curl's page is `.github/board/site/index.html` in its repository. Its Audit tab shows the files of `Audit/Findings` as cards, and its Gaps tab a dashboard. ScOWL has neither findings nor an office that writes them. Curl's buttons that move a finding write to a branch without a pull request, which ScOWL does not allow, so they are left out.

## Acceptance criteria

- [x] The page has the tabs Tasks, Audit and Gaps. `#audit` and `#gaps` in the address open them.
- [x] A file in `Audit/Findings` or `Gap/Findings` shows as a card in the column of its status, with its text.
- [x] The Gaps tab shows what ScOWL does and does not do yet, from the README.
- [x] A tab without findings says so.
- [x] `Audit/README.md` and `Gap/README.md` say how to write a finding.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 7d781c2c 2cf131e2 4fa56535 7ea7ab14 42a205a9.
- 2026-12-30: Doing -> Done. The live board has the tabs Audit and Gaps. Tried in a browser with trial findings of every status, and with none.
