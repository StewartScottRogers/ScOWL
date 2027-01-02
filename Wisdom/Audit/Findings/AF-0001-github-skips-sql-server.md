---
title: GitHub does not check SQL Server, so two ontologies are not checked there
status: closed
area: tests
severity: High
tasks: BL-001
---

The `check` workflow passes with 70 tests run and 178 skipped. The SQL Server tests are skipped because `ghcr.io` answers `403 Forbidden` for the private images, although the repository has Read access to the package. AdventureWorks and Wide World Importers have no other database, so nothing checks them on GitHub.

Checked again on 2026-12-30: the `check` workflow runs all 248 tests, none skipped. The cause was that ScOWL-Wisdom was not on the access list of the package.
