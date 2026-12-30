# scowl

Teach your database what its data means. `scowl` answers SPARQL questions from SQL Server, PostgreSQL, MySQL, MariaDB, Oracle, Firebird, DuckDB and SQLite through your own ontology files.

You need the .NET 10 SDK:

```
dotnet tool install --global ScOWLy.ScOWL --prerelease
scowl describe --ontology my-ontology
scowl ask --ontology my-ontology --database sqlite --connection my.db --query-file question.rq
```

`my-ontology` is a file or a folder of Turtle (`.ttl`), RDF/XML (`.rdf`, `.owl`) and OWL/XML (`.owx`) files.

Give ScOWL a database login that can only read.

ScOWL is early. It understands a part of SPARQL, and refuses the rest with a message. SQL Server needs Microsoft's ODBC Driver 17 or 18, and on Linux and macOS also unixODBC. The [manual](https://github.com/StewartScottRogers/ScOWL#readme) has all the options, what works, and a sample ontology.
