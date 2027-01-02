# ScOWL-Nest test databases

Installing this package also installs the engine for .NET: `Microsoft.Data.Sqlite` or `DuckDB.NET.Data.Full`.

| Package | Runs on |
|---|---|
| `ScOWLy.Nest.Sqlite` | Windows, Linux (also Alpine) and macOS, on x64 and ARM64; .NET and .NET Framework |
| `ScOWLy.Nest.DuckDb` | Windows, Linux (not Alpine) and macOS, on x64 and ARM64; .NET 8 or later |

On .NET Framework, set `<PlatformTarget>x64</PlatformTarget>` (or `x86` or `ARM64`) in your project; without it the SQLite library is not found.

The files are in your build output, under `nest-databases/`, one for each dataset:

| File | What it holds |
|---|---|
| `gaps` | Missing values |
| `names` | Names that are hard to quote |
| `chinook` | A music store |
| `northwind` | A small trading company |
| `sakila` | A DVD rental shop |
| `contoso` | An electronics retailer, about 685,000 rows |

Open a file read-only, or copy it before you write to it. All people are made up. `THIRD-PARTY-LICENSES.txt` names where the data comes from.
