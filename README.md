# ScOWL-Nest

Loaded, throwaway test databases for AI programming agents. An agent starts any mix of them in seconds, several agents can do so at once, and every copy cleans itself up.

It is part of the [ScOWL](https://github.com/StewartScottRogers/ScOWL) family. [ScOWL-Wisdom](https://github.com/StewartScottRogers/ScOWL-Wisdom) says what the well-known databases here mean.

```sh
./scowl-nest list
./scowl-nest prepare postgres/chinook sqlserver/gaps sqlite/names    # once per computer
./scowl-nest up postgres/chinook sqlserver/gaps sqlite/names         # prints an ID and connection strings
./scowl-nest down <id>
```

| Dataset | What it is | Engines |
|---|---|---|
| `gaps` | Our own: missing values | all |
| `names` | Our own: names that are hard to quote | all |
| `chinook` | A music store, 11 tables | all |
| `adventureworks` | Microsoft's bicycle maker, 71 tables | SQL Server |
| `wideworldimporters` | Microsoft's wholesaler, 48 tables | SQL Server |
| `sakila` | A DVD rental shop, 15 tables | all |
| `northwind` | Microsoft's small trading company, 13 tables | all |
| `contoso` | A retailer, about half a million rows, 8 tables | all |
| `airline` | Flight bookings, about 11 million rows, 9 tables | PostgreSQL |

You need the .NET 10 SDK, and Docker for the server databases. The engines are SQL Server, PostgreSQL, MariaDB, MySQL, Firebird, Oracle Database Free, SQLite and DuckDB. In the table below, "all" means every engine; Oracle leaves out `gaps` and `names`. SQLite and DuckDB are files and need no Docker.

**[AGENTS.md](AGENTS.md) has every command and rule**, for people as well as agents. [Docs/Adding.md](Docs/Adding.md) says how to add a dataset or an engine.

The databases are for tests only. Their passwords are public, and they listen on your own computer only. Preparing an Oracle database downloads an image with Oracle Database Free and accepts its [licence terms](https://www.oracle.com/downloads/licenses/oracle-free-license.html). Preparing a SQL Server database downloads Microsoft's image and accepts its [licence terms](https://go.microsoft.com/fwlink/?linkid=857698) for the free Developer edition.

The code and our own datasets have the [MIT licence](LICENSE.txt). Each `dataset.json` names the licence of its data.
