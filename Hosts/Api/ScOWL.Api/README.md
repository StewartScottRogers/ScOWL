# ScOWL.Api

Teach your database what its data means. `ScOWL.Api` asks SPARQL questions of SQL Server, PostgreSQL, MySQL, MariaDB, Oracle, Firebird, DuckDB and SQLite from C#, through your own ontology files.

```
dotnet add package ScOWLy.ScOWL.Api --prerelease
```

```csharp
using ScOWL.Api;

ScOWLResult result = await ScOWLClients.CreateDefault().RunAsync(
    ["ask", "--ontology", "my-ontology", "--database", "sqlite", "--connection", "my.db", "--query-file", "question.rq", "--format", "json"]);
Console.Write(result.ExitCode == 0 ? result.StandardOutput : result.StandardError);
```

It runs the same commands as the `scowl` command line, inside your own program. An error does not throw: `ExitCode` is then not 0, and `StandardError` says why.

Give ScOWL a database login that can only read.

ScOWL is early. It understands a part of SPARQL, and refuses the rest with a message. SQL Server needs Microsoft's ODBC Driver 17 or 18, and on Linux and macOS also unixODBC. The [manual](https://github.com/StewartScottRogers/ScOWL#readme) has all the options, what works, and a sample ontology.
