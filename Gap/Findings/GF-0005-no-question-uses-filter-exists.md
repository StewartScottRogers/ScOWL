---
title: No checked question uses FILTER EXISTS, so no agent finds an example and no test tries it
status: closed
area: ontologies, tests
severity: Medium
tasks: BL-027
---

ScOWL 0.4.0-preview.8 answers `FILTER EXISTS` (ScOWL's BL-052). On 2027-01-02, no `.rq` file under `Ontologies/` used it:
those that test for something used `FILTER NOT EXISTS` only. The same release says more about paths (`/`, `^` and `|`),
and `^` is the least shown.

Tried on 2027-01-02 on SQLite, and still refused, so a README that says so is right: `ROUND(SUM(?x))` and `CEIL`, and a
path with `+`, such as everybody under a manager.

Checked again on 2027-01-02: five questions use `FILTER EXISTS` or a `^` path, and every database gives the checked answers.
