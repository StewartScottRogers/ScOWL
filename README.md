# ScOWL

> **ScOWL: teach your database what its data means.**

**Status: just started.** The command line and the .NET API run, but their only command is `status`. No ontology feature is written yet.

## What ScOWL will be

A database stores rows. It does not say what they mean. An *ontology* is a map of that meaning: a customer is a person or a store, and customers place orders.

ScOWL will put an ontology on top of a database you already have, so that people and AI agents can ask questions in terms of meaning instead of tables. It is written in C# on .NET 10 and uses the open standards RDF and OWL. AdventureWorks, Microsoft's sample database, is the planned example.

## What is here

| Folder | What it is for |
|---|---|
| `Ontology/` | The library, and its tests |
| `CommandLine/` | The commands, shared by the program and the API |
| `Hosts/ScOWL/` | The command-line program, `scowl` |
| `Hosts/Api/` | The .NET API, which runs the same commands from C# code |
| `Hosts/Mcp/` | The MCP server, `scowl-mcp`, which will let AI agents use ScOWL |

## Build it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
dotnet build ScOWL.slnx
dotnet test ScOWL.slnx
dotnet run --project Hosts/ScOWL/ScOWL.Console -- status
```

## Use it from C#

Reference the `Hosts/Api/ScOWL.Api` project. There is no NuGet package yet.

```csharp
using ScOWL.Api;

ScOWLResult result = await ScOWLClients.CreateDefault().RunAsync(["status"]);
Console.Write(result.StandardOutput);
```

## The book

The cookbook is **ScOWLy: The ScOWL Cookbook**, in [StewartScottRogers/ScOWLy](https://github.com/StewartScottRogers/ScOWLy).

## The name

Schema + OWL. This project is not related to [phenoscape/scowl](https://github.com/phenoscape/scowl), a Scala library for writing OWL.

## License

MIT. See [LICENSE.txt](LICENSE.txt).
