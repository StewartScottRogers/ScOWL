# Build your own SQL Server and Oracle images

The SQL Server and Oracle images are **not public**, so `docker pull` cannot get them. The project's owner keeps private copies for their own use, and nobody else can pull those. Build your own with the steps below. You get the same database under the same local name: `scowl-nest/testdb-<engine>-<dataset>`.

The steps are written for an AI agent: run each command as it is. Nothing asks a question or opens a browser.

**Building accepts the vendor's licence, for whoever runs it:** [SQL Server Developer edition](https://go.microsoft.com/fwlink/?linkid=857698) (not for production), [Oracle Database Free](https://www.oracle.com/downloads/licenses/oracle-free-license.html). If you act for a person who has not agreed to this, ask them first.

## 1. Check what you need

| Command | It works when | If not |
|---|---|---|
| `git --version` | It prints a version | Install [Git](https://git-scm.com/downloads) |
| `dotnet --version` | It prints `10.` and more | Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) |
| `docker info --format "{{.OSType}}"` | It prints `linux` | Start Docker, with Linux containers |

Disk: allow 5 GB for the first SQL Server image and 15 GB for the first Oracle image. Memory for Docker: a running copy takes 2.5 GB (SQL Server) or 3 GB (Oracle). SQL Server runs on x64 processors; on ARM, Docker has to emulate one.

## 2. Get the project

```sh
git clone https://github.com/StewartScottRogers/ScOWL-Nest.git
cd ScOWL-Nest
```

Run every later command in this folder. In PowerShell or cmd, write `.\scowl-nest` for `./scowl-nest`.

## 3. Choose the datasets

| Engine | Datasets |
|---|---|
| `sqlserver` | `gaps`, `names`, `chinook`, `northwind`, `sakila`, `contoso`, `adventureworks`, `wideworldimporters`, `airline` |
| `oracle` | `gaps`, `names`, `chinook`, `northwind`, `sakila`, `contoso`, `adventureworks`, `wideworldimporters`, `airline` |

A database is written `<engine>/<dataset>`, such as `sqlserver/chinook`.

## 4. Build

This is the step that replaces `docker pull`. Name the databases you chose, any number of them; the two below are an example. The first build downloads the server, which can take a long time, so run it in the background, or with a time limit of at least 30 minutes. It is safe to run again.

```sh
./scowl-nest prepare sqlserver/chinook oracle/chinook
```

It worked when the exit code is 0 and the JSON on stdout lists each database under `prepared`. On the very first run, build text for the tool itself appears on stderr; that is not an error.

`docker images` then shows each image three times, with the tags `latest`, the server's version and a fingerprint. They are one image.

## 5. Check it

`verify` starts a private copy, compares every value with the source, and stops the copy. Run it once for each database that you built.

```sh
./scowl-nest verify sqlserver/chinook
./scowl-nest verify oracle/chinook
```

It worked when the exit code is 0 and the JSON has `"verified"`.

## 6. Use it

```sh
./scowl-nest up sqlserver/chinook --minutes 60
```

The JSON has an `id`, and for each database a `connection` (read only), an `adminConnection` and the `parts`. When you finish, stop your own set with its ID:

```sh
./scowl-nest down <id>
```

In Oracle, put every table and column name in double quotes, such as `"film"`. Its `gaps` and `names` differ a little from the other engines: `./scowl-nest describe oracle/gaps` says how.

## When a command fails

The error is JSON on stderr: `error` says what is wrong, `next` says what to do.

| Exit code | Meaning | Do this |
|---|---|---|
| 1 | Failed | Read `error`. For a download or network fault, run the command again |
| 2 | Command line not understood, or no database has that name | Check the spelling against `./scowl-nest list` |
| 3 | Not prepared yet | Run step 4 |
| 4 | No memory left | Stop one of your own sets, or raise `SCOWL_NEST_MEMORY_GB` |
| 5 | Docker is not running | Start Docker |
| 6 | Not enough disk to prepare it | Free some disk, or set `SCOWL_NEST_DISK_CHECK=0` if Docker keeps its images on another drive |
