# ScOWL

> **ScOWL: teach your database what its data means.**

**Status: just started.** The projects are empty starters. Nothing works yet.

## What ScOWL will be

A database stores rows. It does not say what they mean. An *ontology* is a map of that meaning: a customer is a person or a store, and customers place orders.

ScOWL will put an ontology on top of a database you already have, so that people and AI agents can ask questions in terms of meaning instead of tables. It is written in C# on .NET 10 and uses the open standards RDF and OWL. AdventureWorks, Microsoft's sample database, is the planned example.

## What is here

| Folder | What it is for |
|---|---|
| `Ontology/` | The library, and its tests |
| `Hosts/ScOWL/` | The command-line program, `scowl` |
| `Hosts/Mcp/` | The MCP server, `scowl-mcp`, which will let AI agents use ScOWL |

## Build it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
dotnet build ScOWL.slnx
dotnet test ScOWL.slnx
dotnet run --project Hosts/ScOWL/ScOWL.Console
```

## The book

The cookbook is **ScOWLy: The ScOWL Cookbook**, in [StewartScottRogers/ScOWLy](https://github.com/StewartScottRogers/ScOWLy).

## The name

Schema + OWL. This project is not related to [phenoscape/scowl](https://github.com/phenoscape/scowl), a Scala library for writing OWL.

## License

MIT. See [LICENSE.txt](LICENSE.txt).
