# Adding an ontology

`Ontologies/adventureworks` is the example to copy.

1. The database must be in ScOWL-Nest. `scowl-nest describe <database>` lists its tables, and with a table's name its columns.
2. Make `Ontologies/<the dataset's name>/` with `database.txt`: every database in ScOWL-Nest that ScOWL can read, one on each line, such as `sqlite/chinook`.
3. In `ontology/`, say what things mean in one or more files, and where they are in the database in `tables.ttl`. Only `tables.ttl` names tables and columns. Give every class and property a label, and a comment where the label can be misread.
4. In `questions/`, write one `.rq` file for each question, starting with a comment that asks it in plain words. Every question has an `ORDER BY` that leaves no ties, so its answer is always the same.
5. Work out each answer with plain SQL on the database. Run `dotnet run check.cs <name>`, which prints ScOWL's answer when there is no `.csv` yet. Save it as `<question>.csv` only when the two agree. If they do not, find out which is wrong.
6. Write `README.md`: what is covered, the words, what surprises people. Keep it under a page.
7. Add it to the table in the top `README.md`, and run `dotnet run check.cs`.
