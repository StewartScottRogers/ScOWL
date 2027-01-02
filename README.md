# ScOWL

> **ScOWL: teach your database what its data means.**

<a href="https://stewartscottrogers.github.io/ScOWL/"><img src="https://github.com/StewartScottRogers/ScOWL/raw/gource/gource.gif" alt="Gource animation of ScOWL's commit history across every branch - click to watch in 4K, full screen" width="800"></a>

### [▶ Watch in 4K, full screen](https://stewartscottrogers.github.io/ScOWL/)

*Every commit on every branch, human and AI, drawn by [Gource](https://gource.io). It is made again after every push to `master`, and daily when another branch has new commits.*

### Code coverage

[![Code coverage: lines and branches covered by the tests - click for the full report](https://github.com/StewartScottRogers/ScOWL/raw/gource/coverage/badge.svg)](https://stewartscottrogers.github.io/ScOWL/coverage/)

*How much of the code the tests run, measured on the same schedule as the video. The [full report](https://stewartscottrogers.github.io/ScOWL/coverage/) shows each project. The tests that need a SQL Server, a PostgreSQL, a MySQL or a MariaDB do not run there, so most of the code that talks to one counts as not covered.*

### [▦ Live task board](https://stewartscottrogers.github.io/ScOWL/board/)

*What is planned, in progress and done. The [live task board](https://stewartscottrogers.github.io/ScOWL/board/) reads the files in [`Tasks/`](Tasks/README.md) and the open pull requests, and refreshes itself every two minutes.*

## Status: early, and read-only (figures below dated 2026-12-31)

ScOWL answers questions from SQL Server, PostgreSQL, MySQL, MariaDB, Oracle, Firebird, DuckDB and SQLite through an ontology. It understands three ontology formats and a small part of SPARQL so far.

- **Size.** `ScOWL.slnx` lists 28 production projects and 28 test projects.
- **Tests.** 1,709 tests pass on Windows, 130 of them against a real SQL Server, 138 against a real PostgreSQL, 126 against a real MySQL, 126 against a real MariaDB, 134 against a real Firebird and 127 against a real DuckDB. All of them also pass on Linux, and there 138 more against a real Oracle Database. On macOS the 1,055 that need no database server pass, and the others have not been tried.
- **Gates.** Every compiler warning is an error. GitHub builds every pull request on Linux, tests it, also against a real PostgreSQL, SQL Server, MySQL, MariaDB, Oracle and Firebird, and checks its formatting. It does this on Windows too, without the last four, and on macOS without any server. All three use a real DuckDB. It does the same with `master` after each push. A change to only the task board or to Markdown files that no package holds is not built on macOS. A change reaches `master` only through a pull request that passed.
- **Releases.** [Downloads](#download) for Windows, Linux and macOS. [NuGet packages](#nuget-packages) are built and tried with every release, starting with 0.4.0-preview.1.

| Part | Works | Not yet |
|---|---|---|
| Ontology files | Turtle (`.ttl`), RDF/XML (`.rdf`, `.owl`) and OWL/XML (`.owx`). Any number of files, mixed, in any order. ScOWL uses classes, properties, `rdfs:subClassOf`, `rdfs:subPropertyOf`, `owl:equivalentClass`, `owl:equivalentProperty`, `owl:inverseOf`, labels, comments, `rdfs:domain` and `rdfs:range`. [What it makes of them](#what-scowl-does-with-them) | Drawing conclusions from [other OWL statements](#what-scowl-does-not-use). Rules (SWRL) in OWL/XML, and other formats |
| Links to tables | R2RML with tables, views, templates, columns, constants and joins | A class that differs from row to row. R2RML's SQL queries are [refused on purpose](#no-sql-in-ontology-files) |
| Questions | SPARQL `SELECT [DISTINCT]`, also [inside a question](#a-question-inside-a-question), triple patterns, `OPTIONAL`, `UNION`, `MINUS`, `BIND`, `VALUES`, `FILTER` with comparisons, `IN`, `&&`, `\|\|` and `!`, `+`, `-`, `*` and `/`, the functions `CONTAINS`, `STRSTARTS`, `STRENDS`, `LCASE`, `UCASE`, `STR`, `LANG`, `CONCAT`, `STRLEN`, `SUBSTR`, `ABS`, `ROUND`, `CEIL`, `FLOOR`, `REPLACE` for plain texts, `xsd:integer`, `xsd:decimal`, `xsd:double`, `xsd:string`, `YEAR`, `MONTH`, `DAY`, `IF`, `COALESCE` and `BOUND`, `REGEX` for plain texts, `FILTER EXISTS` and `NOT EXISTS`, also with `!`, `&&` and `\|\|`, paths of properties with `/`, `^` and `\|`, `COUNT`, `SUM`, `AVG`, `MIN`, `MAX`, `GROUP BY`, `HAVING`, `ORDER BY`, `LIMIT`, `OFFSET` | Other functions and the rest of SPARQL |
| Databases | SQL Server, PostgreSQL, MySQL, MariaDB, Oracle, Firebird, DuckDB and SQLite | Every other database |
| Writing | | Everything. ScOWL can create no SQL but `SELECT` |

A question or a link to a table that is not supported is refused with a message that names it. An OWL statement that is not supported gives a warning. ScOWL never skips either silently.

### What ScOWL does with them

An answer holds what these statements say follows from the database:

| The ontology says | So a question also finds |
|---|---|
| `ex:Store rdfs:subClassOf ex:Party` | every store when it asks for a `ex:Party` |
| `ex:title rdfs:subPropertyOf ex:name` | a title when it asks for a name |
| `ex:Shop owl:equivalentClass ex:Store` | every store when it asks for a `ex:Shop`, and the other way round |
| `ex:label owl:equivalentProperty ex:name` | a name when it asks for a label, and the other way round |
| `ex:owns owl:inverseOf ex:owner` | that the owner of a store `ex:owns` the store |
| `ex:owner rdfs:domain ex:Owned` | whatever has an owner when it asks for a `ex:Owned` |
| `ex:owner rdfs:range ex:Person` | every owner when it asks for a `ex:Person` |

They work together, at any depth: the `rdfs:domain` of a property is also the `rdfs:range` of its inverse. `owl:equivalentClass`, `owl:equivalentProperty` and `owl:inverseOf` are used only between two things with names of their own, and `owl:inverseOf` only where the values are things, because a text can have no property.

`scowl describe` lists these tables too. Columns after the table of a class, as in `Sales.Store (OwnerID)`, mean that the things of the class are the values in those columns. `read backwards` after the columns of a property means that the row's thing is its value.

### What ScOWL does not use

OWL can say more than ScOWL uses yet. An answer can then miss something, so `ask`, `check` and `describe` write a warning to standard error for each kind of such statement. The answer and the exit code stay the same, and an agent sees the warnings too. For example:

```
scowl ask: warning: ScOWL does not use symmetric properties (owl:SymmetricProperty), so an answer can miss something. The ontology files have 1. The first is about <http://example.com/marriedTo>, in people.ttl line 12.
```

You get a warning for:

- **Classes:** `owl:equivalentClass` with anything but a named class, `owl:unionOf`, `owl:disjointUnionOf`, `owl:intersectionOf`, `owl:oneOf`, `owl:hasKey` and restrictions.
- **Properties:** `owl:equivalentProperty` with anything but a named property, `owl:inverseOf` with anything but a named property whose values are things, `owl:propertyChainAxiom`, and symmetric, transitive and reflexive properties.
- **Single things:** `owl:sameAs`, and facts in the ontology files, such as `ex:norway a ex:Country`. ScOWL finds things only in the database.
- **`owl:imports`** of an ontology that you did not give with `--ontology`. ScOWL downloads nothing.

Statements that only forbid something, such as `owl:disjointWith`, give no warning, because no answer grows by them. ScOWL does not check that the data obeys them.

## What this is

A database stores rows. It does not say what they mean. An *ontology* is a map of that meaning: a customer is a person or a store, and customers place orders.

ScOWL puts an ontology on top of a database you already have, so that people and AI agents can ask questions in terms of meaning instead of tables. It is written in C# on .NET 10 with no packages, and uses the W3C's open standards RDF, OWL, R2RML and SPARQL.

## Download

Get the file for your computer from the [latest release](https://github.com/StewartScottRogers/ScOWL/releases/latest). There is nothing to install: .NET is inside.

| Your computer | File that ends in |
|---|---|
| Windows | `win-x64.zip` |
| Mac with an Apple chip | `osx-arm64.tar.gz` |
| Linux | `linux-x64.tar.gz`, or `linux-arm64.tar.gz` for ARM |

1. Unpack it.
2. Open a terminal in the new folder.
3. Run `./scowl describe Customer --ontology Samples/AdventureWorks`. In Windows' older Command Prompt, write `scowl` instead of `./scowl`.

The programs are not signed, so Windows and macOS may warn you the first time. `START-HERE.txt` in the folder says what to do then. For any other computer, [build it from source](#build-and-test).

## NuGet packages

These need the .NET 10 SDK. They are on NuGet.org from version 0.4.0-preview.1 on. Oracle, MySQL, MariaDB, Firebird and DuckDB need 0.4.0-preview.2 or later.

| Package | What it is | Install |
|---|---|---|
| `ScOWLy.ScOWL` | The command line, `scowl` | `dotnet tool install --global ScOWLy.ScOWL --prerelease` |
| `ScOWLy.ScOWL.Mcp` | The MCP server for AI agents, `scowl-mcp` | `dotnet tool install --global ScOWLy.ScOWL.Mcp --prerelease` |
| `ScOWLy.ScOWL.Api` | ScOWL for your own C# program | `dotnet add package ScOWLy.ScOWL.Api --prerelease` |

## Try it

These commands build ScOWL from source. With a download, write `./scowl` instead of `dotnet run --project Hosts/ScOWL/ScOWL.Console --`.


[`Samples/AdventureWorks`](Samples/AdventureWorks) describes a small part of Microsoft's sample database in three files: what people and stores are, what selling means, and which tables hold them. This needs no database:

```
dotnet run --project Hosts/ScOWL/ScOWL.Console -- describe Sales.Customer --ontology Samples/AdventureWorks
```

It prints:

```
Customer  <http://example.com/adventureworks/Customer>
  Someone who buys from the company: a person, a store, or a person who buys for a store.
  In the database: Sales.Customer
  - buyer  <http://example.com/adventureworks/buyer>: Party  Who the customer is.
  - person  <http://example.com/adventureworks/person>: Person  The person who orders: for themselves, or for the customer's store.
  - store  <http://example.com/adventureworks/store>: Store  The store that the customer is.
```

With an AdventureWorks database, ask who ordered for more than 100. Save this as `question.rq`:

```sparql
PREFIX aw: <http://example.com/adventureworks/>
SELECT ?name ?total WHERE {
  ?order aw:placedBy ?customer ; aw:total ?total .
  OPTIONAL { ?customer aw:store ?store . ?store aw:name ?storeName }
  OPTIONAL { ?customer aw:person ?person . ?person aw:firstName ?first ; aw:lastName ?last }
  BIND(COALESCE(?storeName, CONCAT(?first, " ", ?last)) AS ?name)
  FILTER(?total > 100)
} ORDER BY DESC(?total) LIMIT 10
```

```
dotnet run --project Hosts/ScOWL/ScOWL.Console -- ask --ontology Samples/AdventureWorks --database sqlserver --connection "Server=localhost;Database=AdventureWorks2022;Trusted_Connection=yes" --query-file question.rq
```

The question does not say which tables hold stores, people and orders, or how they are joined. The ontology does. A store has a contact person too, so a customer can have both `aw:store` and `aw:person`, and `COALESCE` takes the store's name first: each order is answered once. Asked with `aw:buyer`, which means either of the two, such an order is answered twice, once under each name. The tests run the sample against tables with the same names and rows of our own. An earlier form of it, without first names, was also tried on Microsoft's AdventureWorks 2022 on SQL Server, where `check` found all of its 11 linked columns.

## Using the command line

| Command line | What it does |
|---|---|
| `scowl describe [name]` | Says what a class, a table or a property means. Without a name, lists every class |
| `scowl check` | Compares the ontology's links with the columns that the database really has, and their types |
| `scowl coverage [table]` | Lists the tables and columns that [the ontology leaves out](#finding-what-the-ontology-leaves-out) |
| `scowl draft` | Writes [a first ontology](#drafting-a-first-ontology) for a database |
| `scowl ask` | Answers a SPARQL question |
| `scowl explain` | Shows the SQL that a question becomes, [without running it](#seeing-the-sql-of-a-question) |
| `scowl test` | Compares the answers to [saved questions](#testing-saved-questions) with the ones you expect |
| `scowl status`, `--version`, `--help` | About ScOWL itself |

| Option | Meaning |
|---|---|
| `--ontology <file or folder>` | Give it once for each file or folder. All files become one ontology, and a contradiction between two files is an error that names both |
| `--database <kind>` | `sqlserver`, `postgresql`, `mysql`, `mariadb`, `oracle`, `firebird`, `duckdb` or `sqlite` |
| `--connection <information>` | For SQL Server, an ODBC connection string. For PostgreSQL, `Host=myserver;Database=mydatabase;Username=me;Password=secret` or a `postgresql://` address. For MySQL, the same settings or a `mysql://` address. For MariaDB, the same settings or a `mariadb://` address. For Oracle, the same settings, with the name of the service as the `Database`, or an ODBC connection string with `DBQ=`. For Firebird, the same settings, with the path or the alias that the database has on the server. For DuckDB and SQLite, the path of the file. To keep a password off the command line, set the variable `SCOWL_CONNECTION` instead |
| `--base <IRI>` | What the names in a draft begin with. `http://example.com/` unless you say otherwise |
| `--questions <folder>` | The saved questions that `scowl test` asks |
| `--query <SPARQL>` or `--query-file <file>` | The question |
| `--format csv` or `json` | The W3C's formats for SPARQL answers. CSV unless you say otherwise |
| `--most-answers <number>` | Stops after that many answers, and says so |
| `--timeout <seconds>` | Stops a question that takes longer, in the database too, and fails. `ask` and `test` take it; `test` gives each question that long. Without it, a question can take any time |

Answers go to standard output, and messages go to standard error. The exit codes are:

| Exit code | Meaning |
|---|---|
| 0 | The command succeeded |
| 1 | The work could not be done, `check` found a missing column, texts where the ontology files say numbers or a column whose type cannot hold its datatype, or `test` found a wrong answer |
| 2 | The command line was not understood |

Ctrl+C, and Ctrl+Break on Windows, stop a question, also in the database, and also while `scowl` is still connecting or reading the tables. `scowl` then says `scowl: stopped.` It ends with the exit code that an interrupted program has anyway: 130, or `0xC000013A` on Windows. A command that has not stopped after 2 seconds is ended, as it is by a second press. The question of a program that is killed outright can go on in the database.

A time limit and an MCP client's cancellation stop a question in the same way. PostgreSQL, MySQL, MariaDB and Firebird have 5 seconds to stop. After that, or when they cannot be asked, ScOWL closes the connection, and the server may go on with the question. For SQL Server and Oracle, ScOWL can only ask the driver to cancel. Connecting is given up at once, but when the server no longer answers a question, the call lasts as long as the driver waits, which can be without end. Ctrl+C still ends `scowl` after 2 seconds.

SQL Server needs Microsoft's ODBC Driver 17 or 18, and on Linux and macOS also unixODBC. PostgreSQL needs nothing: ScOWL speaks its network protocol itself. It was tested with versions 17, 18 and 19. MySQL needs nothing either, and was tested with versions 8.0, 8.4 and 9.7. MariaDB needs nothing, and was tested with versions 10.6, 11.8 and 12.3. ScOWL cannot sign in to MariaDB as a user whose sign-in is `ed25519` or `parsec`. Oracle needs Oracle Database 23ai or later, and [Oracle's Instant Client](https://www.oracle.com/database/technologies/instant-client/downloads.html): the Basic Light package and the ODBC package of the same version. On Windows, run `odbc_install.exe` from its folder as an administrator. Elsewhere it also needs unixODBC, and `odbc_update_ini.sh` from its folder registers the driver. It was tested on Linux with Oracle Database Free 26ai and driver 23.26, and has not been tried on Windows and macOS. Firebird needs nothing, and was tested with versions 4 and 5. ScOWL signs in with Firebird's Srp, not with the older `Legacy_Auth`. DuckDB needs [its own library](https://duckdb.org/install), the one for C and C++: `duckdb.dll`, `libduckdb.so` or `libduckdb.dylib`. Put it beside `scowl`, or in a folder of the `PATH` on Windows and in `/usr/local/lib` elsewhere. It was tested with versions 1.5 and 2.0. SQLite needs nothing on Windows and macOS, and on Linux the SQLite library (`libsqlite3`).

> **Give ScOWL a database login that can only read.** ScOWL writes nothing but `SELECT` statements and sends every value in a question separately from the SQL. The login is the protection that does not depend on ScOWL being free of mistakes.

ScOWL encrypts a PostgreSQL, MySQL or MariaDB connection when the server can, but then trusts any certificate. Over a network, add `SslMode=verify-full`, which also makes sure that it is the right server. ScOWL asks these databases themselves to refuse every change on the connection. MySQL sometimes needs the password itself to sign in. ScOWL then sends it only to a server on the same computer, or with `SslMode=verify-full`.

An IRI finds only the thing whose IRI is written exactly so: `<…/01>` does not find `<…/1>`, and `<…/SMITH>` does not find `<…/smith>`. Other values are compared and sorted by the database's own rules. In most SQL Server, MySQL and MariaDB databases `"smith"` therefore also finds `Smith`, and many databases sort `Ab` after `ab`. `CONTAINS`, `STRSTARTS` and `STRENDS` always tell capitals from small letters. To ignore them on every database, write `CONTAINS(LCASE(?name), "smith")`. These functions treat a column without a datatype in the ontology files as a text, even when it holds numbers. A question that compares such a column with a number, or adds it up, is refused when the column holds texts: in SPARQL a text is no number, and a database would compare `"9.5"` and `9` as texts.

To calculate with a property, as in `SUM(?price * ?quantity)`, ScOWL must know that it is a number. Give the property an `rdfs:range`, or its column an `rr:datatype`, of `xsd:integer`, `xsd:decimal` or `xsd:double`. The narrower types of `xsd:integer`, such as `xsd:int`, `xsd:long` and `xsd:positiveInteger`, work too, and a result is then an `xsd:integer`. An `xsd:float` is calculated with as an `xsd:double`. Dividing by zero gives no value. One question can calculate with `+`, `-`, `*` and `/` at most 500 times. Each database keeps its own number of digits of a result such as 1/3, and SQLite keeps at most ten after the point.

A value is always answered as one of its column's `rr:datatype`: ScOWL writes it as that datatype does, such as `1` in a boolean column as `true`, and refuses the question, naming the column, when the value is none, such as `2` as a boolean, `13.75` as an integer or a date without a time as an `xsd:dateTime`. `scowl check` lists the columns whose type cannot hold their datatype. A column of texts can be linked as numbers, and an answer then shows those of its texts that are numbers. A question that compares, sorts or calculates with it, also with `MIN`, `MAX`, `SUM` or `AVG`, is refused and names the column: as texts, `"100"` comes before `"60"`, and some databases make 0 of a text that is no number. `scowl check` lists these columns. Give such a column a number type, or link a view that turns its texts into numbers.

A conversion gives no value for what cannot be converted. `xsd:integer`, and `CEIL` and `FLOOR` of a column of whole numbers, also give none for a number of more than 64 bits. `xsd:string` of a column needs a column of texts. A text from the database becomes a number only with `xsd:integer` or `xsd:decimal`, only from a column of texts, and only when its datatype is `xsd:string`: at most 18 digits, and 10 after the point, or 15 in all for `xsd:decimal` on SQLite. Oracle and Firebird cannot do that yet, and MySQL and MariaDB make only an `xsd:integer` of a text. A database that cannot refuses the question. `REPLACE` takes plain texts without signs of regular expressions, and always tells capitals from small letters. A conversion that ScOWL cannot be sure of, such as `xsd:string` of a number, is refused, and so are `xsd:boolean`, `xsd:dateTime` and `xsd:float`. SQLite keeps a word such as `abc` in a column of numbers. Calculations, totals, averages and `FILTER` leave it out there, and do not count it as 0.

`ROUND` takes the larger of two whole numbers that are equally near, as the SPARQL standard says: 2.5 becomes 3, and -2.5 becomes -2. `YEAR`, `MONTH` and `DAY` need a property that the ontology files call an `xsd:date` or an `xsd:dateTime`. The standard has them only for the second. To count a missing number as zero, write `SUM(COALESCE(?price, 0))`.

A path follows one property after another, as `?person e:parent/e:name ?name` does. `^` goes from the value back to the thing, as `?parent ^e:parent ?child` does, and `e:name|e:title` takes either property. Brackets group them. As the SPARQL standard says, an answer is there once for each way along a path: a grandparent who is reached through two parents is there twice, unless you write `DISTINCT`. Paths that repeat a property, with `+`, `*` or `?`, and paths with `!` are not supported yet. The paths of one question have at most 500 steps, counted again for each value after a path.

A time is answered with the offset that it is stored with, such as `2026-01-31T23:30:00+02:00`. PostgreSQL's `timestamptz` and the `TIMESTAMP` of MySQL and MariaDB keep no offset, so they are answered in UTC, with a `Z`. When the ontology calls a column of texts an `xsd:dateTime`, `FILTER` and `HAVING` compare the texts as moments on every database, with a space or a `T` between date and time, and take one without an offset for UTC. A text that is no date with a time is then in no answer. Firebird stops with an error at one that only looks like it, such as February 30. SQLite also compares its `TIMESTAMP` and `DATETIME` columns as moments. `ORDER BY`, `MIN` and `MAX` compare the stored texts there, so they are only right when all times of a column have the same offset and are written in one way.

PostgreSQL compares keys of different types, such as a number with a text, only for equality. It answers with an error when one property is a number in one table and a text in another.

ScOWL opens a DuckDB file so that DuckDB refuses every change, and reads no other file, although DuckDB itself would read one that has the name of a table. DuckDB lets nobody read a file while another program has it open for changes.

Oracle refuses every change to a row on ScOWL's connection. It would still let a login that may do so create or drop a table, but ScOWL sends nothing but a `SELECT`.

**Empty texts in Oracle.** Oracle stores an empty text in a `VARCHAR2` or `CHAR` column as `NULL`, so it cannot be told from a missing value. ScOWL treats it as missing: the row has no such property, and a question that needs it leaves the row out. An empty `CLOB` that was written with `EMPTY_CLOB()` stays an empty text. A `CHAR` is answered without the spaces that Oracle fills it up with, a `DATE` with a time as a date and time, and a time with an offset in UTC.

Oracle's driver takes at most 64 KB of SQL for one question, and Oracle cannot compare texts of more than about 32 KB, which ScOWL needs for an answer. ScOWL stops with an error at both limits, and never leaves part of an answer out.

Firebird refuses every change too. It allows 256 tables in one question, and ScOWL can need more than one for each part of a large question. A text in an answer can have up to 32,765 bytes. ScOWL stops with an error at both limits, and never leaves part of an answer out.

To MySQL and MariaDB, each database is a schema, and one server can hold many. `check` and `coverage` read the tables of the database in `--connection`, and those of each other database that the ontology files name, as in `Person.Address`. `coverage` lists every table of the databases it reads. `draft` has no ontology files, so it reads only the database in `--connection`. A table that is named without a database is looked for only there. A `TINYINT(1)`, which is also what they make of `BOOLEAN`, is answered as true or false.

Names are different: PostgreSQL usually keeps them in small letters, and Oracle and Firebird in capitals, so ScOWL finds `sales.customer` when your ontology says `Sales.Customer`.

A dot in `rr:tableName` separates a schema from a name. Where there is no table `Address` in a schema `Person`, ScOWL reads the table or view whose whole name is `Person.Address`, but only one that the database finds without a schema: in your search path, or in your own or default schema. A table that you may not read counts as absent. So the same ontology fits a SQLite or Firebird database, which has no schemas. `scowl check` and `scowl coverage` do not look at where a table is found: they also count such a table in another schema, where a question does not find it.

### Drafting a first ontology

`scowl draft` reads the tables, columns and keys of a database, and writes an ontology with its links to them. It changes no file and no database. The command is new in 0.4.0-preview.4.

```
scowl draft --database sqlite --connection shop.db > shop.ttl
```

A table becomes a class, and a column and a foreign key become properties. This is a part of what it writes for a table `Purchase`:

```turtle
db:Purchase.ref-CustomerId a owl:ObjectProperty ;
    rdfs:label "Customer by CustomerId" ;
    rdfs:domain db:Purchase ;
    rdfs:range db:Customer .
```

The file answers questions at once:

```
scowl ask --ontology shop.ttl --database sqlite --connection shop.db --query "PREFIX db: <http://example.com/> SELECT ?name (SUM(?total) AS ?spent) { ?purchase db:Purchase.ref-CustomerId ?customer ; db:Purchase.Total ?total . ?customer db:Customer.Name ?name } GROUP BY ?name ORDER BY ?name"
```

```
name,spent
Ada,170
Grace,99.5
```

**A person has to correct a draft.** A database knows the names of its columns, but not what they mean. Give classes and properties the names that people use, explain them with `rdfs:comment`, and take out what nobody will ask about. A table or view without a primary key is left out, with a warning that names it, because nothing says which row is which.

### Finding what the ontology leaves out

`scowl check` goes from the ontology to the database, and `scowl coverage` goes the other way. It lists every table and column that no link uses, so that no question can reach them. The command is new in 0.4.0-preview.4. Here the shop's database has new columns and a new table since the draft:

```
scowl coverage --ontology shop.ttl --database sqlite --connection shop.db
```

```
Not linked in Customer: Phone, Email
Table not linked: Supplier (2 columns)
5 of 9 columns linked, in 2 of 3 tables.
```

Give a table to see only that one, as in `scowl coverage Customer`. Leaving something out is no mistake, so the exit code is 0. Views are listed too, and tables that belong to the database program itself are not.

### Seeing the SQL of a question

`scowl explain` takes the same ontology, database and question as `scowl ask`, and shows the SQL instead of an answer. It runs no part of the question. It connects only to read the names and types of the columns, because they decide how the SQL is written. SQLite is also handed the SQL to prepare, so that a question too large for it is refused here too. The command is new in 0.4.0-preview.4.

It also warns about mistakes that SPARQL allows: a misspelled variable, and a `MINUS`, `EXISTS` or `NOT EXISTS` that has no variable in common with the rest of the question. Here `?custmer` is misspelled, so `MINUS` takes nothing away and `scowl ask` would list every customer:

```
scowl explain --ontology Samples/AdventureWorks --database sqlserver --query "PREFIX aw: <http://example.com/adventureworks/> SELECT ?customer WHERE { ?customer a aw:Customer MINUS { ?custmer aw:buyer <http://example.com/adventureworks/party/292> } }"
```

```
scowl explain: warning: MINUS shares no variable with what stands before it, so it takes nothing away. Inside it: ?custmer. Before it: ?customer.
scowl explain: warning: ?custmer is mentioned only once, and there is also ?customer. Is it misspelled?
SELECT q.s0
FROM (
SELECT DISTINCT t0.[CustomerID] AS s0
FROM [Sales].[Customer] AS t0
WHERE t0.[CustomerID] IS NOT NULL
) AS q
```

A variable that is mentioned only once is ordinary: in `?order aw:placedBy ?customer`, a `?customer` that nothing else needs only says that there is one. So `scowl explain` warns only when another variable has nearly the same name, or when no pattern mentions it.

### Testing saved questions

`scowl test` asks every question in a folder, and compares each answer with the one that you expect. Run it after you change an ontology, or when you update ScOWL. The command is new in 0.4.0-preview.4.

Save each question as a `.rq` file, and its answer beside it as a `.csv` file with the same name. `scowl ask` writes such a file. Check it before you save it, because `scowl test` takes it for the truth.

```
scowl test --ontology shop.ttl --database sqlite --connection shop.db --questions questions
```

```
WRONG  questions\customers.rq
       1 row missing: Linus
right  questions\spent.rq
1 of 2 questions have the expected answer.
```

The exit code is 0 only when every answer is right. A question without a `.csv` file counts as wrong, and a folder without questions is a failure. Values are compared as texts, so `1.50` is not `1.5`. The order of the rows counts only when the question has `ORDER BY`. Rows that are equal in everything that `ORDER BY` names can come in any order, so name enough to tell all rows apart.

### A question inside a question

A `SELECT` inside braces is answered by itself, and the question around it uses what it selects. So a question can be about a total. This one asks for the buyers who spent more than the average buyer:

```sparql
PREFIX aw: <http://example.com/adventureworks/>
SELECT ?name ?spent WHERE {
  { SELECT ?buyer (SUM(?total) AS ?spent) WHERE { ?order aw:placedBy ?customer ; aw:total ?total . ?customer aw:buyer ?buyer } GROUP BY ?buyer }
  { SELECT (AVG(?each) AS ?average) WHERE {
      { SELECT ?buyer (SUM(?total) AS ?each) WHERE { ?order aw:placedBy ?customer ; aw:total ?total . ?customer aw:buyer ?buyer } GROUP BY ?buyer } } }
  ?buyer aw:name ?name
  FILTER(?spent > ?average)
}
```

The inner `SELECT` can group, calculate, use `HAVING` and `DISTINCT`, and hold more of them. ScOWL refuses by name what it cannot answer exactly:

- `ORDER BY`, `LIMIT`, `OFFSET` or `VALUES` after the braces of an inner `SELECT`.
- An inner `SELECT` inside `OPTIONAL`, `UNION`, `MINUS`, `EXISTS` or `NOT EXISTS`.
- One that could give the same row twice. Add `DISTINCT`, or `GROUP BY` and select every variable that it groups by.
- A result that could be missing or a fixed term, or that comes from different kinds of columns.
- `MIN` or `MAX` without `GROUP BY`, which has no value when nothing matches.
- `xsd:string`, or reading a number from a text, on what an inner `SELECT` calculates.

It is not in a release yet.

A question with more than 2,000 statements, `FILTER`s, `BIND`s and other parts is refused, because planning it would take very long. The values after `VALUES` do not count. This limit is not in a release yet either.

### No SQL in ontology files

R2RML lets a mapping hold a SQL query of its own, with `rr:sqlQuery`. ScOWL refuses it. Everything ScOWL sends to a database is a `SELECT` that it wrote itself, and that would no longer be true if text from an ontology file could reach the database. ScOWL would have to understand every database's SQL to know what such a text does, because even a `SELECT` can call a function that changes something. PostgreSQL, MySQL, MariaDB, Oracle, Firebird, DuckDB and SQLite would still refuse most changes on ScOWL's connection. SQL Server would not, so there only the login would be left.

Create a view in the database instead, and name it with `rr:tableName`, as you would a table. Then the person who may change the database decides which SQL runs in it.

## Using ScOWL from C#

`ScOWL.Api` runs the same commands inside your own program, without starting a `scowl` process. Add the package `ScOWLy.ScOWL.Api`, or reference the `Hosts/Api/ScOWL.Api` project:

```csharp
using ScOWL.Api;

ScOWLResult result = await ScOWLClients.CreateDefault().RunAsync(["describe", "Customer", "--ontology", "Samples/AdventureWorks"]);
Console.Write(result.StandardOutput);
```

A `ScOWLResult` holds the `ExitCode`, the `StandardOutput` and the `StandardError`. An unknown command does not throw: it returns exit code 2, with the message in `StandardError`.

## Using ScOWL from an AI agent

`scowl-mcp` is an MCP server with five tools, `describe`, `ask`, `explain`, `draft` and `coverage`. All of them only read, and `ask` gives at most 200 answers at a time. Each takes at most one argument, a text: `name` for `describe`, `query` for `ask` and `explain`, `base` for `draft` and `table` for `coverage`. Only `query` must be there. An argument that the tool does not have, or that is not a text, gets an error result that names it. It is in the [download](#download) too. Get or build it, set `SCOWL_CONNECTION`, and give your agent this command: 

```
Hosts/Mcp/ScOWL.Mcp/bin/Debug/net10.0/scowl-mcp --ontology Samples/AdventureWorks --database sqlserver
```

It speaks the MCP version of 2026-07-28 and the older ones from 2024-11-05, 2025-03-26, 2025-06-18 and 2025-11-25, over standard input and output. Each agent starts its own server. It answers a message that it cannot read with an error and goes on: one that is not JSON, names a member twice, has half of a Unicode character such as `\ud800`, or is longer than 4,194,304 characters. It works on one tool at a time. An agent can cancel a call. A call that waits for its turn then never starts, and one that runs stops, also while ScOWL is still connecting or reading the tables. ScOWL tells the database to stop working on it. A MySQL, MariaDB, PostgreSQL or Firebird server that has not stopped after 5 seconds has its connection closed. The ODBC drivers for SQL Server and Oracle cannot be stopped while they connect, so ScOWL no longer waits for them. While they read the tables, ScOWL can only ask the driver to stop, and a server that no longer answers can keep the call waiting. MySQL, MariaDB and PostgreSQL can be told only over a second connection. If ScOWL cannot make one, for example because the user may not have two at once, it stops waiting and closes its own, and the question may go on in the database until it ends by itself. When the input ends, the server gives its tools 1 second to finish, then cancels them, sends no answer for them, and ends. It was tested with Claude Code and with the official C# and TypeScript client libraries.

**It may go off line, and it never takes the agent down with it.**

- Nothing is opened until a tool is called. When the ontology or the database cannot be opened, the tool's answer says which and why, and the server goes on.
- Every tool call has 120 seconds, or what `--timeout <seconds>` says. A tool that is over its time is stopped. One that does not stop within 10 seconds more is left behind, and the next call is answered.
- After 3 tools that crashed or did not stop, every tool answers that ScOWL is off line, until the server is started again.
- The file `%LOCALAPPDATA%\darkfactory\tools-off` (on Linux and macOS, `~/.local/share/darkfactory/tools-off`) turns the tools off while it is there.

**What it was tried on.** A release is tried with Claude Code, and its tests speak all five protocol versions above. The build of 2027-01-01 was connected to Claude Code 2.1.358, which spoke 2026-07-28. To go back to the release before, name it:

```
dotnet tool update --global ScOWLy.ScOWL.Mcp --version 0.4.0-preview.8 --allow-downgrade
```

## Build and test

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
dotnet build ScOWL.slnx
dotnet test ScOWL.slnx
```

The tests in `ScOWL.Databases.SqlServer.IntegrationTests` create a database of their own and drop it at the end. They use LocalDB on Windows, or the server in the variable `SCOWL_TEST_SQLSERVER`, such as `Server=myserver;UID=me;PWD=secret`. Those in `ScOWL.Databases.PostgreSql.IntegrationTests` do the same on the server in `SCOWL_TEST_POSTGRESQL`, such as `Host=localhost;Username=postgres;Password=secret`. Those in `ScOWL.Databases.MySql.IntegrationTests` use `SCOWL_TEST_MYSQL` and `SCOWL_TEST_MARIADB`, both such as `Host=localhost;Username=root;Password=secret`. Those in `ScOWL.Databases.Oracle.IntegrationTests` use `SCOWL_TEST_ORACLE`, such as `Host=localhost;Database=FREEPDB1;Username=system;Password=secret`, and make users of their own. Those in `ScOWL.Databases.Firebird.IntegrationTests` use `SCOWL_TEST_FIREBIRD`, such as `Host=localhost;Username=SYSDBA;Password=secret`, on a server that runs on Linux. Without a server they are skipped. Those in `ScOWL.Databases.DuckDb.IntegrationTests` make a file of their own, and are skipped without DuckDB's library.

To check that answers are right, `RandomQuestionTests` asks thousands of random questions of each database. It compares each answer with that of a small evaluator that follows the SPARQL standard word for word and shares no code with the planner.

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
| `Hosts/Mcp/` | The MCP server: `scowl-mcp` (`ScOWL.Mcp`), and the library it is built on |
| `CommandLine/Abstractions/` | What a command is: its interface, its input and output, and the exit codes |
| `CommandLine/Cli/` | Help, version, and finding the command to run |
| `CommandLine/Commands/` | `describe`, `check`, `coverage`, `draft`, `ask`, `explain` and `test` |
| `CommandLine/Composition/` | The lists of commands, formats and databases. The only place that knows them all |
| `Foundation/`, `Rdf/` | The base error type, and RDF statements with the `IRdfReader` that every format implements |
| `Formats/` | One folder for each ontology format |
| `Ontology/` | Merges the files, finds contradictions, and knows classes and properties |
| `Mapping/` | Reads R2RML: which table holds what |
| `Query/` | Reads SPARQL and plans a query that belongs to no one database |
| `Databases/` | `Abstractions` has the `IDatabaseProvider` that every database implements. `Sql` and `Odbc` are shared help for providers. Each other folder is one database |
| `Samples/` | Ontologies to try |
| `Wisdom/` | [Ontologies for well-known databases](Wisdom/README.md), with checked questions and their tests. It was the repository ScOWL-Wisdom |
| `Nest/` | [Loaded, throwaway test databases](Nest/README.md) for AI agents. It was the repository ScOWL-Nest |
| `Tasks/` | The [task board](Tasks/README.md): one file for each task |
| `Audit/`, `Gap/` | The rules for [audit findings](Audit/README.md) and [gaps](Gap/README.md), which have tabs of their own on the live board |
| `.claude/` | The rules, commands and script of the task board, and the job descriptions of the sub-agents, for Claude Code |
| `.github/` | The workflows that check, release and make the pages, the live task board's page, and their tools |

## Add a format, a database or a command

Many people and AI agents can do this at the same time, because each addition is a folder of its own and one line in a list.

- **A format:** implement `IRdfReader` in `Formats/<Name>/`, as [`Formats/Turtle`](Formats/Turtle) does. Its tests link [`ReaderContractTests.cs`](Formats/ReaderContractTests.cs), which every format must pass. Add it to `ReaderCatalogue.cs`.
- **A database:** implement `IDatabaseProvider` in `Databases/<Name>/`, as [`Databases/SqlServer`](Databases/SqlServer) does. Its tests link [`ProviderContractTests.cs`](Databases/ProviderContractTests.cs), which every database must pass. Add it to `DatabaseCatalogue.cs`.
- **A command:** implement `IScOWLCommand` and add it to [`CommandCatalogue.cs`](CommandLine/Composition/ScOWL.Composition.UnitLibrary/CommandCatalogue.cs). The command line and the .NET API then both have it.

Add the new projects to `ScOWL.slnx` as single lines in the folder that is already there. Git keeps both sides when two branches add lines to these lists.

The build stops when a format or database references another one, or when the engine references any of them. Change the interfaces in `Rdf/` and `Databases/Abstractions/` rarely, and in a change of their own, because everybody builds on them.

## Read more

- [ScOWLy: The ScOWL Cookbook](https://scowly.ohreallymedia.com/) - the book for ScOWL, free to read online
- [Surl](https://github.com/StewartScottRogers/Surl) - a sister project: the server for every request curl can make
- [Snip](https://github.com/StewartScottRogers/Snip) - a sister project: one command line for files and data

## Credits

Palantir showed many businesses what an ontology can do when it is the foundation of a software platform, and its work is an influence on ScOWL; see [its overview of an ontology](https://www.palantir.com/docs/foundry/ontology/overview/). ScOWL itself is built on open standards from the World Wide Web Consortium (W3C): [OWL 2](https://www.w3.org/TR/owl2-overview/), [R2RML](https://www.w3.org/TR/r2rml/) and [SPARQL 1.1](https://www.w3.org/TR/sparql11-query/). ScOWL is not connected with or endorsed by Palantir.

## The name

Schema + OWL. This project is not related to [phenoscape/scowl](https://github.com/phenoscape/scowl), a Scala library for writing OWL.

## License

MIT. See [LICENSE.txt](LICENSE.txt). It covers everything here but what is listed below.

| Folder | Licence |
|---|---|
| `Wisdom/` | MIT, in [Wisdom/LICENSE.txt](Wisdom/LICENSE.txt) |
| Files copied into `Wisdom/compat/` | Apache 2.0, as [Wisdom/compat/NOTICE.md](Wisdom/compat/NOTICE.md) lists them |
| Files copied into `Wisdom/hooks/` | Apache 2.0, as [Wisdom/hooks/NOTICE.md](Wisdom/hooks/NOTICE.md) lists them |
| `Nest/` | MIT, in [Nest/LICENSE.txt](Nest/LICENSE.txt). Each `Datasets/*/dataset.json` names the licence of its data |
| Files copied into `Nest/compat/` | As [Nest/compat/LICENSE](Nest/compat/LICENSE) says |
| Files copied into `Nest/hooks/` | As [Nest/hooks/session-sync/LICENSE](Nest/hooks/session-sync/LICENSE) says |

Some things still come from the archived repository ScOWL-Nest: `Nest/Datasets/` downloads data from its release
[data-1](https://github.com/StewartScottRogers/ScOWL-Nest/releases/tag/data-1), and its earlier downloads stay there too.
