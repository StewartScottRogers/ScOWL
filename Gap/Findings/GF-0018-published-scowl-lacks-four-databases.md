---
title: The published ScOWL package cannot ask MySQL, MariaDB, DuckDB or Firebird
status: closed
area: databases
severity: High
tasks: BL-085
---

`ScOWLy.ScOWL.Api` 0.4.0-preview.1 answers `unknown database`, so 16 test projects are skipped. A release was asked for on 2026-12-30, and accepted.

Checked again on 2026-12-30 with 0.4.0-preview.2: all 248 tests pass, none skipped.
