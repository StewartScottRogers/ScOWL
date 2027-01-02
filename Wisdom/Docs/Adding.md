# Adding an ontology

`Ontologies/adventureworks` is the example to copy.

1. The database must be in ScOWL-Nest. `scowl-nest describe <database>` lists its tables, and with a table's name its columns.
2. Make `Ontologies/<the dataset's name>/` with `database.txt`: every database in ScOWL-Nest that ScOWL can read, one on each line, such as `sqlite/chinook`.
3. In `ontology/`, say what things mean in one or more files, and where they are in the database in `tables.ttl`. Only `tables.ttl` names tables and columns. Give every class and property a label, and a comment where the label can be misread.
4. In `questions/`, write one `.rq` file for each question, starting with a comment that asks it in plain words. Every question has an `ORDER BY` that leaves no ties, so its answer is always the same.
5. Work out each answer with plain SQL on the database. Add a test project for each database (below), and run it: the test prints ScOWL's answer when there is no `.csv` yet. Save it as `<question>.csv` only when the two agree. If they do not, find out which is wrong.
6. Write `README.md`: what is covered, the words, what surprises people. Keep it under a page. Name every class and property there; where that does not fit, list the rest in `words.md` and link it. `check.cs` holds you to it.
7. Add it to the table in the top `README.md`, and run `dotnet run check.cs`.

## A test project

`Tests/<Ontology>.<Engine>/`, such as `Tests/Chinook.Postgres/`, holds two files copied from another project. The folder's name says what is tested, and the class in `Tests.cs` needs no change. List the project in `Tests/Contracts.slnx` and `ScOWL-Wisdom.slnx`, and put a server's image in `Tests/images.txt`.
