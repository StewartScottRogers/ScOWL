---
title: AdventureWorks, Wide World Importers and airline are tested on few of the databases ScOWL-Nest has them on
status: accepted
area: ontologies, tests
severity: Medium
tasks: BL-015, BL-016, BL-017
---

`Docs/Adding.md` says that `database.txt` lists every database in ScOWL-Nest that ScOWL can read. On 2027-01-01, ScOWL-Nest's README names images of these that no `database.txt` lists:

| Dataset | Tested here | Has an image too |
|---|---|---|
| `airline` | PostgreSQL | SQL Server, MariaDB, MySQL, Firebird, Oracle |
| `adventureworks` | SQL Server, PostgreSQL | MariaDB, MySQL, Firebird, Oracle |
| `wideworldimporters` | SQL Server, PostgreSQL | MariaDB, MySQL, Firebird, Oracle |

Not in these tasks: Oracle, which needs jobs of its own on GitHub, and SQLite and DuckDB, which ScOWL-Nest's packages do not carry for these three.

Accepted on 2027-01-01 under the Chief of Staff's "Everybody to work today" (board, then gaps and missing tests).

Airline, found on 2027-01-01: the ontology takes airports, airplane models and flights from the views `airports`, `airplanes` and `timetable`. ScOWL-Nest's `Datasets/airline/tables.json` has only the base tables, and its MariaDB image has no such views, so airline stays on PostgreSQL only (BL-015 is blocked).
