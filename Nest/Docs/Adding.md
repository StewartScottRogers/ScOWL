# Adding a dataset or an engine

## A small dataset of our own

Each one tests one hard thing. `Datasets/gaps` is the example to copy.

1. `Datasets/<name>/dataset.json`: `about`, `tests` (the one hard thing), `licence`, and `facts`, which are questions with known answers. Write their SQL so that every engine understands it: names in double quotes, no `TOP` or `LIMIT`.
2. `Datasets/<name>/tables.json`: the tables, one that others link to before those that link to it. Types: `int`, `bool`, `date`, `datetime`, `text(n)`, `decimal(p,s)`.
3. `Datasets/<name>/rows/<table>.jsonl`: one JSON array for each row, with the values in the order of the columns. Dates are `2025-01-31` and `2025-01-31T23:59:59`. Set `rowsFile` in `tables.json` when a table's name makes a bad file name.
4. Run `scowl-nest prepare sqlite/<name>`, then `scowl-nest verify sqlite/<name>`, and the same for the other engines.

Work out each answer from the rows, not from the query's result, or the check proves nothing.

## A well-known dataset

The data is downloaded, never kept in git. Prefer rows as JSON, because one file then fills every engine.

**From JSON.** `Datasets/chinook` is the example. `download` names the file, its SHA-256, and `cleanText` when missing values are written as empty text. The file is an object with a list of rows for each table, and each row an object with a value for each column. Write `tables.json` as for a dataset of our own. Work out the known answers from the file with a small script, not from a database. When the code that reads rows changes, raise `RowReader` in `Fingerprint`.

**From a script or from CSV files,** when there is no JSON. Set `format` in `download`. `sql` reads the rows out of a script's `INSERT` statements (`Datasets/sakila`, `Datasets/northwind`). `csv-7z` reads a 7z file with one CSV file for each table, named after it (`Datasets/contoso`). Write `tables.json` yourself. A column or table that you leave out is skipped, such as a picture. A column that `tables.json` has and the source does not is refused. `verify` compares every value of the database with what was read from the source, so compare what was read with the source once.

**From a PostgreSQL dump.** `Datasets/airline` is the example. Fill in `backup` with `"engine": "postgres"`; a `.gz` file is unpacked. The dump must drop and create the database that `backup` names.

**From a SQL Server backup.** `Datasets/adventureworks` is the example. It works in that engine only.

1. Check that its licence allows it, and name the licence in `dataset.json`.
2. Fill in `backup`: where it is, its SHA-256, the database's name, and the file name each logical file in it gets. Put `[]` in `tables.json`.
3. Run `scowl-nest prepare` and `scowl-nest up`. The container is named `scowl-nest-<engine>-<name>-<id>-1`.
4. Write its tables, in a Unix shell or Git Bash:

   ```sh
   docker exec -i scowl-nest-sqlserver-<name>-<id>-1 //opt/mssql-tools18/bin/sqlcmd -C -b -I -y 0 -S localhost -U reader -P Nest-Read-1 -d <database> \
     < Engines/sqlserver/describe.sql | python Engines/sqlserver/describe.py > Datasets/<name>/tables.json
   ```

5. Add `facts`. Run `scowl-nest record <database>`, which writes `hashes.json`: there are no rows to compare a backup with, so `verify` compares each table with this. Then run `scowl-nest verify`. Do the same for a PostgreSQL dump, and again when a backup changes.
6. Tell ScOWL-Wisdom by message. Its folder for this database has the same name.

## An engine

1. `Engines/<name>/engine.json`: `about`, `kind` (`container` or `file`), `memoryMb` and, for a server, its `version`. Its other files go beside it.
2. A class in `Tool/ScOWL.Nest.UnitLibrary`, and its line in `NestCommands`. For a server, derive from `ContainerEngine`, as `PostgresEngine` does. For a file, implement `IDatabaseEngine`, as `SqliteEngine` and `DuckDbEngine` do, through `FileEngine`.
3. Its words for the column types in `SqlDialect`, and in `CatalogType` what its catalog calls them. `Catalog` gives its queries for columns and keys, and `CreateConnection` its .NET driver.
4. The data must be in the image, so not in a folder that the base image declares as a volume. The image needs `sh`, `timeout`, `date`, `tail` and `sleep`, and a server that logs to a file only names it in `LogFile`. `ContainerEngine` does the rest: the port, the labels and stopping.
5. When the engine's licence allows publishing, set `registry` in `engine.json` as PostgreSQL does, and say so in a new decision, as 25 does.
6. The datasets that are not backups must give the same known answers on it. Add it to the integration tests.
