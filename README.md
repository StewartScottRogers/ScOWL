# ScOWL

> **ScOWL: teach your database what its data means.**

<a href="https://stewartscottrogers.github.io/ScOWL/"><img src="https://github.com/StewartScottRogers/ScOWL/raw/gource/gource.gif" alt="Gource animation of ScOWL's commit history across every branch - click to watch in 4K, full screen" width="800"></a>

### [▶ Watch in 4K, full screen](https://stewartscottrogers.github.io/ScOWL/)

*Every commit on every branch, human and AI, drawn by [Gource](https://gource.io). It is made again after every push to `master`, and daily when another branch has new commits.*

### Code coverage

[![Code coverage: lines and branches covered by the tests - click for the full report](https://github.com/StewartScottRogers/ScOWL/raw/gource/coverage/badge.svg)](https://stewartscottrogers.github.io/ScOWL/coverage/)

*How much of the code the tests run, measured on the same schedule as the video. The [full report](https://stewartscottrogers.github.io/ScOWL/coverage/) shows each project. The MCP server is a placeholder with no tests, so it is not counted.*

## Status: just started (figures below dated 2026-12-27)

The command line and the .NET API run, but their only command is `status`. **No ontology feature is written yet**, and ScOWL does not connect to a database yet.

- **Size.** `ScOWL.slnx` lists 8 production projects and 5 test projects.
- **Tests.** 18 tests pass on Windows and Linux. macOS has not been tried.
- **Gates.** Every compiler warning is an error. GitHub builds and tests `master` on Linux after each push, as part of making the video. Nothing checks a change before it is merged yet.
- **Releases.** None yet: no downloads and no NuGet packages. [Build it from source](#build-and-test).

### What is built

| Part | State |
|---|---|
| Command line, `scowl` | Works: `--help`, `--version` and `status` |
| .NET API, `ScOWL.Api` | Works: runs the same commands from C# code |
| MCP server, `scowl-mcp` | Placeholder: it says that nothing is implemented, and ends with exit code 1 |
| Ontology library | Placeholder: it holds only the status message |
| Reading a database | Not started |

## What this is

A database stores rows. It does not say what they mean. An *ontology* is a map of that meaning: a customer is a person or a store, and customers place orders.

ScOWL will put an ontology on top of a database you already have, so that people and AI agents can ask questions in terms of meaning instead of tables. It is written in C# on .NET 10 and will use the open standards RDF and OWL. AdventureWorks, Microsoft's sample database, is the planned example.

## Using the command line

After [building](#build-and-test), run `scowl` from the root of the repository:

```
dotnet run --project Hosts/ScOWL/ScOWL.Console -- status
```

It prints:

```
ScOWL is a starter project. Nothing is implemented yet.
```

What follows `--` goes to `scowl`:

| Command line | What it does |
|---|---|
| `scowl`, `scowl -h` or `scowl --help` | Lists the commands and options |
| `scowl --version` | Prints the version |
| `scowl status` | Says how far along ScOWL is |

Results go to standard output, and error messages go to standard error. The exit codes are:

| Exit code | Meaning |
|---|---|
| 0 | The command succeeded |
| 2 | The command line was not understood, such as an unknown command |

## Using ScOWL from C#

`ScOWL.Api` runs the same commands inside your own program, without starting a `scowl` process. Reference the `Hosts/Api/ScOWL.Api` project:

```csharp
using ScOWL.Api;

ScOWLResult result = await ScOWLClients.CreateDefault().RunAsync(["status"]);
Console.Write(result.StandardOutput);
```

A `ScOWLResult` holds the `ExitCode`, the `StandardOutput` and the `StandardError`. An unknown command does not throw: it returns exit code 2, with the message in `StandardError`.

## Using ScOWL from an AI agent

Not yet. `scowl-mcp` will be an MCP server that lets AI agents use ScOWL. Today it is a placeholder that no MCP client can connect to.

## Build and test

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
dotnet build ScOWL.slnx
dotnet test ScOWL.slnx
```

## Work on it with Claude Code

On Windows, `hrdrClaudeNative.cmd` sets up everything and starts Claude Code on this repository. It:

- installs or updates git, the GitHub CLI, Node.js, Claude Code, the ByteRover MCP server, [herdr](https://herdr.dev) and the .NET 10 SDK
- uses the checkout it is in, or clones ScOWL into `%USERPROFILE%\ScOWL` when it is run from anywhere else
- opens Claude in a herdr tab

> **Warning:** the script starts Claude with `--dangerously-skip-permissions`. Claude then runs commands and changes files without asking you first. Read the script before you run it, and use it only on a computer where you accept that.

## Repository layout

Projects are grouped by what they do. Each `.UnitTests` project sits beside the project it tests.

| Folder | Holds |
|---|---|
| `Hosts/ScOWL/` | The command-line program, `scowl` (`ScOWL.Console`) |
| `Hosts/Api/` | The .NET API: `ScOWL.Api`, and the client it is built on, `ScOWL.Api.UnitLibrary` |
| `Hosts/Mcp/` | The MCP server, `scowl-mcp` (`ScOWL.Mcp`) |
| `CommandLine/Abstractions/` | What a command is: its interface, its input and output, and the exit codes |
| `CommandLine/Cli/` | Help, version, and finding the command to run |
| `CommandLine/Composition/` | The commands, and the list of them |
| `Ontology/` | The ontology library |
| `.github/` | The workflow that makes the video and the coverage report, and its tools |

To add a command, write a class that implements `IScOWLCommand` and add it to [`CommandCatalogue.cs`](CommandLine/Composition/ScOWL.Composition.UnitLibrary/CommandCatalogue.cs). The command line and the .NET API then both have it.

## Read more

- [ScOWLy: The ScOWL Cookbook](https://github.com/StewartScottRogers/ScOWLy) - the book for ScOWL. One recipe is planned, and none are written yet
- [Surl](https://github.com/StewartScottRogers/Surl) - a sister project: the server for every request curl can make
- [Snip](https://github.com/StewartScottRogers/Snip) - a sister project: one command line for files and data

## The name

Schema + OWL. This project is not related to [phenoscape/scowl](https://github.com/phenoscape/scowl), a Scala library for writing OWL.

## License

MIT. See [LICENSE.txt](LICENSE.txt).
