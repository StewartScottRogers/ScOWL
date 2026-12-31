---
title: The release workflow trusts actions that others can change
status: closed
area: security
severity: Medium
tasks: BL-042
---

`.github/workflows/release.yml` names its actions by a tag, such as `NuGet/login@v1` and `actions/checkout@v7`. The owner of an action, or somebody who takes over the account, can move a tag to other code. The next release would then run it, with the right to publish on nuget.org and to write to this repository.

See it with `git grep -n "uses:" .github/workflows`.

**Expected:** the full commit of each action, with the version in a comment. The container of Oracle in `check.yml` is already named that way. No sign of misuse was found.

**Checked again on 2026-12-31, after the fix:** gone. Every action in `release.yml` is named by its full commit.
