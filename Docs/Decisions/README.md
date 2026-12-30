# Decisions

Each one says what was decided and why. Do not undo one without a new decision that names it.

1. **Agents come first** (Stewart, 2026-12-27). The commands, output and documents are made for AI programming agents. People come second.
2. **Databases only** (Stewart, 2026-12-27). Ontology files for the well-known databases are in ScOWL-Wisdom, those for ScOWL's tests in ScOWL. So this repository can serve any program, and depends on none of them.
3. **Two sorts of dataset** (Stewart, 2026-12-27). Small ones designed to test one hard thing each, for ScOWL. Large well-known ones, for ScOWLy.
4. **`up` never builds.** Building an image can outlast the time limit an agent's tools have. `prepare` is separate, and `up` says when it is needed.
5. **`down` needs an ID.** Agents share a computer. A command that stops everything would stop other agents' work.
6. **Containers stop themselves.** `timeout` inside the container ends it. Nothing on the computer has to keep watch, so nothing is left behind when an agent disappears.
7. **One limit on memory for all agents together.** A database that does not fit is refused with exit code 4, not started slowly.
8. **The SQL Server image is built on each computer and not published.** We could not confirm that Microsoft lets us publish an image that holds SQL Server. PostgreSQL's licence allows it, so the check on GitHub publishes those, and `prepare` downloads one when it can and builds it when it cannot.
9. **Fixed, documented passwords.** The data is public and made to be thrown away, and the ports are open to this computer only (127.0.0.1).
10. **Small datasets are written once,** as `tables.json` and rows in text, and loaded into every engine from that. So each engine must give the same answers.
11. **Chinook is loaded from its author's JSON file into every engine,** not from the script for each. The scripts name the tables differently (`InvoiceLine`, `invoice_line`), so a question would need another form in each engine. On 2026-12-27 every table was compared with the one that the author's PostgreSQL script makes, and they were equal. `cleanText` is needed for that: the file writes missing values as empty text, and one city with a space at its end.
12. **All published images are tags of one package,** `ghcr.io/stewartscottrogers/scowl-nest`. GitHub refuses pushes for some minutes after it makes a new package (seen 2026-12-27), and this way a new database needs no new package.
13. **The reader of a backup sees every row and value** (2026-12-27). Wide World Importers hides customers from any login outside its sales territories and masks bank accounts, so `reader` counted 0 customers. Loading turns its security policy off and grants UNMASK. A test of row security turns the policy on again with `adminConnection`.
14. **Rows may come from another database's script or from CSV files** (2026-12-27), so that Sakila, Northwind and Contoso are the same in every engine. Sakila is jOOQ's port, which has lost the accented letters of the original. Contoso is the 100K size; larger sizes have not been tried.
15. **GitHub publishes only the images that the tests prepared** (2026-12-27). Contoso and airline are too large to build at every push, so each computer builds them.
16. **DuckDB inserts rows that link to their own table one at a time, parents first** (2026-12-27). It refuses them in one statement. This keeps the same foreign keys as in the other engines.
17. **Known answers are written so that every engine takes them** (2026-12-27): every name in double quotes, no `CAST` to a whole number, no comparison of a truth with `'1'` and no date written as text. `verify` compares numbers by value, because engines write 9.9 and 9.90 and 232860.0 differently.
18. **MariaDB and MySQL take names in double quotes and text without backslash escapes** (2026-12-27), set in the image, so that one SQL works in every engine.
19. **The MariaDB, MySQL, Firebird and Oracle images are not published** (2026-12-27). Their licence texts have not been read here. Each computer builds them, as for decision 8.
20. **`verify` goes through the connection strings that agents get** (2026-12-29), with each engine's .NET driver, not the command line inside the container. It also compares the schema and every value, and writes with `adminConnection`, on its private copy.
21. **A backup is compared with recorded hashes** (2026-12-29). It has no rows to compare with, so `hashes.json` only shows that a table changed, not that it was ever right.
22. **Everything is verified weekly, not on every push** (2026-12-29): the large ones take too long. The weekly run builds every image itself.
23. **Docker names say what they hold** (Stewart, 2026-12-29). A container is `scowl-nest-<engine>-<dataset>-<id>-<number>`. An image keeps its fingerprint tag, and gets `latest`, the server's version, and labels for the engine, version, dataset, tables, rows, licence, date and commit.
24. **A local image is `scowl-nest/testdb-<engine>-<dataset>`** (Stewart, 2026-12-30). Container names and the tags of the published package are unchanged.
25. **MariaDB, MySQL and Firebird images are published, and the weekly run publishes every image it verified** (Stewart, 2026-12-30). This replaces decisions 15 and 19. The three servers are open source. SQL Server (decision 8) and Oracle stay unpublished: nothing found allows republishing them.
26. **This repository is set up as ScOWL is** (Stewart, 2026-12-30): a task board, releases, a history video and a coverage report. It stays under ScOWLy in the messages. SQLite and DuckDB files are published as the NuGet packages `ScOWLy.Nest.Sqlite` and `ScOWLy.Nest.DuckDb`. Their names do not start with `ScOWLy.ScOWL`, so that ScOWL's chart does not count them.
27. **SQL Server and Oracle images are never public, and everyone else gets tested instructions** (Stewart, 2026-12-30). Stewart may keep private copies, in a package of their own, for their own use only. Wherever images are listed, say this and link `Docs/BuildYourOwn.md`, which is written for an AI agent to follow in place of `docker pull`. The weekly run runs its `prepare` and `verify` commands on a clean machine.
