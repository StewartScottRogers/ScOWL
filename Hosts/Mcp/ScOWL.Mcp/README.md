# scowl-mcp

Teach your database what its data means. `scowl-mcp` is an MCP server that lets AI agents ask questions of SQL Server, PostgreSQL, MySQL, MariaDB, Oracle, Firebird, DuckDB and SQLite through your own ontology files. Its five tools, `describe`, `ask`, `explain`, `draft` and `coverage`, only read.

You need the .NET 10 SDK:

```
dotnet tool install --global ScOWLy.ScOWL.Mcp --prerelease
```

Put the connection information in the variable `SCOWL_CONNECTION`, and give your agent this command:

```
scowl-mcp --ontology my-ontology --database sqlite
```

Every tool call has 120 seconds, or what `--timeout <seconds>` says. The file `%LOCALAPPDATA%\darkfactory\tools-off` (on Linux and macOS, `~/.local/share/darkfactory/tools-off`) turns the tools off while it is there. To go back to an earlier release, add `--version <version> --allow-downgrade` to `dotnet tool update`.

Give ScOWL a database login that can only read.

A tool's answer is the first text block of its result. When there are warnings, they are in a second block, so the Turtle that `draft` answers can be saved as it is.

ScOWL is early. It understands a part of SPARQL, and refuses the rest with a message. SQL Server needs Microsoft's ODBC Driver 17 or 18, and on Linux and macOS also unixODBC. The [manual](https://github.com/StewartScottRogers/ScOWL#readme) has all the options, what works, and a sample ontology.
