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

- [ ] `Wisdom/` is added with `git subtree add`, its licences unchanged, and all checks pass before `Nest/` is started.
- [ ] `Nest/` is added the same way.
- [ ] Every workflow of the three runs from the top `.github/`, shown by a run of each.
- [ ] One board and one CLAUDE.md, with the cases where two rules differed listed in this file.
- [ ] README.md says which licence covers what, and what still comes from the old repositories' releases.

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

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Blocked. Waits for ScOWLy to say that ScOWL-Wisdom has parked and reported.
- 2027-01-01: Blocked -> Doing. ScOWLy says that ScOWL-Wisdom has parked at d17a947. Criteria at claim: c1195d2b 304579e3 87425421 f0065576 4a33f93f.
