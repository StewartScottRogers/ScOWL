---
id: BL-083
title: Merge ScOWL-Wisdom and ScOWL-Nest into ScOWL
priority: High
assignee: claude
depends-on: []
touches: [Wisdom/**, Nest/**, .github/**, README.md]
created: 2027-01-01
completed:
---
# BL-083: Merge ScOWL-Wisdom and ScOWL-Nest into ScOWL

## Goal

ScOWL holds ScOWL-Wisdom as `Wisdom/` and ScOWL-Nest as `Nest/`, with their history, and no check of either is lost.

## Context

Stewart, 2027-01-01, to the Chief of Staff: "Just complete all the merges". ScOWLy's request is message 20270102T051402Z-ScOWLy-to-ScOWL. It starts when ScOWLy says that Wisdom has parked and reported.

## Acceptance criteria

- [x] `Wisdom/` is added with `git subtree add`, its licences unchanged, and all checks pass before `Nest/` is started.
- [x] `Nest/` is added the same way.
- [ ] Every workflow of the three runs from the top `.github/`, shown by a run of each.
- [x] One board and one CLAUDE.md, with the cases where two rules differed listed in this file.
- [x] README.md says which licence covers what, and what still comes from the old repositories' releases.

## Notes

Survey of 2027-01-01, before anything was added:

- History on `master` is small (Nest 0.5 MB; its 1.3 GB clone is the `gource` branch, which is not merged).
- Nest has pull requests #25 (draft, its BL-013) and #26 open; Wisdom has a branch `bl-025`. Each must be merged or dropped before its subtree is added.
- Names that collide: `check.yml`, `release.yml`, `gource.yml`, the `BL-` task numbers, and the release tags `v*`, which ScOWL and Nest both publish from.
- The images `ghcr.io/stewartscottrogers/scowl-nest` and `scowl-nest-private` need to give the ScOWL repository access (write and read). Without it Nest's publishing fails, and Wisdom's SQL Server tests are skipped without failing. Stewart's: an account setting.
- A Nest release from ScOWL needs a trusted publishing policy on nuget.org for ScOWL's workflow. Stewart's.
- Releases `data-1`, `data-2` and `v0.1.0-preview.*` stay on ScOWL-Nest; `Datasets/*/dataset.json` fetches from them.
- GitHub Pages: a repository has one site. ScOWL's and Nest's come from a `gource` branch, Wisdom's from a workflow. Their two pages have to move under ScOWL's.
- Nest and Wisdom each have their own `global.json` and .NET property files, which stay beside their projects; Nest's `RepositoryTests` takes its folder for the repository's root.


The Wisdom step, from d17a947:

- Baseline (run 53251336721 of ScOWL-Wisdom): 748 tests, 678 passed, 0 failed, 70 skipped; four Oracle jobs, 70 passed.
- Tasks BL-001 to BL-027 are BL-084 to BL-110. GF-0001 to GF-0005 are GF-0018 to GF-0022. AF-0001 is AF-0015.
- `board.yml` and its page are gone: ScOWL's board page shows the tasks and findings of both. The old address stops updating.
- The task board step of Wisdom's check is gone: `check.yml` checks the one board on every pull request.
- Wisdom's check runs when `Wisdom/` changes, as it did when that was a repository.
- `Wisdom/.claude/settings.json`, `compat/` and `hooks/` are as they were. The hook runs only in a session started in `Wisdom/`.

Where the two sets of rules differed (ScOWL's holds, being the same or stricter):

- Approvals: Wisdom's delegation of 2026-12-31 lets the Chief of Staff approve routine matters. ScOWL's chain of command takes them from the level above, the ScOWLy Cookbook Author. Both texts are kept.
- Watching for messages: Wisdom ran `Messages/wait.sh` with a backstop at 17 and 47 minutes; ScOWL runs `.claude/watch-messages.sh` at 7 and 37. ScOWL's holds.
- Only ScOWL requires claims through `task-board.ps1` with a published status and pull requests; Wisdom moved tasks on `master`. ScOWL's holds.


The Nest step, from a76f964:

- Tasks BL-001 to BL-019 are BL-111 to BL-129.
- The workflows are `nest-check.yml`, `nest-weekly.yml` and `nest-release.yml`; releases are tagged `nest-v*` and are never marked as ScOWL's latest.
- Nest's board page and history video are gone: ScOWL's board charts the images, ScOWL's video has Nest's history, and Nest's coverage report is at `coverage/nest/`.
- The task board step of Nest's check is gone: `check.yml` checks the one board.
- Rules that differed (ScOWL's holds or the stricter one): releases are tagged only when Stewart asks (both); watching for messages is ScOWL's way; claims and status are ScOWL's way.
- Left: the image label in `Engines/*/Dockerfile` still names ScOWL-Nest (changing it rebuilds the images); PR #25 of ScOWL-Nest is the branch BL-123-airline-views; nuget.org policy for `nest-release.yml` before a release.

Open: a run of `nest-weekly.yml` from here. Its first scheduled run is Monday 2027-01-04 at 03:17 UTC. It checks every database on both processors and publishes the images, so it was not started by hand during the wind-down. The other workflows have run.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Blocked. Waits for ScOWLy to say that ScOWL-Wisdom has parked and reported.
- 2027-01-01: Blocked -> Doing. ScOWLy says that ScOWL-Wisdom has parked at d17a947. Criteria at claim: c1195d2b 304579e3 87425421 f0065576 4a33f93f.
- 2027-01-02: Doing -> Blocked. Waits for the first scheduled run of nest-weekly.yml on 2027-01-04; anyone can then tick the last open criterion and move it to Done.
