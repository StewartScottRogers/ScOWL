---
title: AdventureWorks, Wide World Importers and airline are tested on few of the databases ScOWL-Nest has them on
status: blocked
area: ontologies, tests
severity: Medium
tasks: BL-098, BL-099, BL-100
---

`Docs/Adding.md` says that `database.txt` lists every database in ScOWL-Nest that ScOWL can read. On 2027-01-01, ScOWL-Nest's README names images of these that no `database.txt` lists:

| Dataset | Tested here | Has an image too |
|---|---|---|
| `airline` | PostgreSQL | SQL Server, MariaDB, MySQL, Firebird, Oracle |
| `adventureworks` | SQL Server, PostgreSQL, MariaDB, MySQL, Firebird | Oracle |
| `wideworldimporters` | SQL Server, PostgreSQL, MariaDB, MySQL, Firebird | Oracle |

Not in these tasks: Oracle, which needs jobs of its own on GitHub, and SQLite and DuckDB, which ScOWL-Nest's packages do not carry for these three.

Accepted on 2027-01-01 under the Chief of Staff's "Everybody to work today" (board, then gaps and missing tests).

Airline, found on 2027-01-01: the ontology takes airports, airplane models and flights from the views `airports`, `airplanes` and `timetable`. ScOWL-Nest's `Datasets/airline/tables.json` has only the base tables, and its MariaDB image has no such views, so airline stays on PostgreSQL only (BL-098 is blocked).

AdventureWorks, tried on 2027-01-01 with ScOWL 0.4.0-preview.7:

- MariaDB and MySQL: all 15 questions give their checked answers, but `scowl check` finds 0 of 315 linked columns. ScOWL reads the columns of the connected database only (`WHERE TABLE_SCHEMA = DATABASE()` in `MySqlSession.cs`), and there each schema, such as `Person`, is a database of its own. Reported as a fault of ScOWL.
- Firebird: it has no schemas, and ScOWL-Nest names a table `"Person.Address"` as one name, which this mapping does not reach.

Wide World Importers maps schemas the same way, so BL-100 waits for the same. It was not run.

Firebird and one mapping (BL-104, 2027-01-01, from ScOWL's source, not run): no, not with ScOWL 0.4.0-preview.7. `SqlIdentifier.ParseTable` reads `"Person.Address"` in quotes as one name, which would fit Firebird but not PostgreSQL or SQL Server. `Person.Address` without quotes is a schema and a name, and `NameResolver` looks for a table named `Address`. Missing: when a database has no table `Address` in a schema `Person` but has one named `Person.Address`, take that one. Asked of ScOWL.

AdventureWorks, done on 2027-01-01 with ScOWL 0.4.0-preview.8 (BL-099): all 20 tests pass on MariaDB, MySQL and Firebird with no change to the mapping or to an answer. The two faults above are fixed (ScOWL #81 and #89).

Wide World Importers, done on 2027-01-01 with ScOWL 0.4.0-preview.8 (BL-100): all its tests pass on MariaDB, MySQL and Firebird on GitHub, with no change to the mapping or to an answer. Airline remains (BL-098).
