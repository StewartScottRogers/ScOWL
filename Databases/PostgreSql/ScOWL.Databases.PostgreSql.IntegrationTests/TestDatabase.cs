namespace ScOWL.Databases.PostgreSql;

/// <summary>
/// A database that these tests create for themselves and drop afterwards, on the server in the environment variable
/// SCOWL_TEST_POSTGRESQL, such as <c>Host=localhost;Username=postgres;Password=secret</c>.
/// </summary>
[TestClass]
public static class TestDatabase
{
    private const string ServerVariable = "SCOWL_TEST_POSTGRESQL";

    private static readonly string? Server = Environment.GetEnvironmentVariable(ServerVariable);
    private static readonly string Name = $"ScOWL_Tests_{Guid.NewGuid():N}";

    // SPARQL sorts texts by the code of their letters. PostgreSQL does so only in a database that asks for it, so the random questions get one that does.
    private const string Exact = "TEMPLATE template0 LOCALE_PROVIDER libc LOCALE 'C'";

    private static readonly string NameForRandomQuestions = $"{Name}_Random";

    /// <summary>Gets what is needed to connect. Without a server, the test is reported as skipped.</summary>
    internal static string ConnectionInformation => ConnectTo(Name);

    /// <summary>Gets what is needed to connect to the database for random questions.</summary>
    internal static string ConnectionInformationForRandomQuestions => ConnectTo(NameForRandomQuestions);

    [AssemblyInitialize]
    public static void Create(TestContext context)
    {
        if (Server is null)
        {
            return;
        }

        // Up to version 18, PostgreSQL compiles a question over tables that it knows little about, which takes longer than answering it.
        Execute(
            $"{Server};Database=postgres",
            $"CREATE DATABASE \"{Name}\"",
            $"ALTER DATABASE \"{Name}\" SET jit = off",
            $"CREATE DATABASE \"{NameForRandomQuestions}\" {Exact}",
            $"ALTER DATABASE \"{NameForRandomQuestions}\" SET jit = off");
        Execute(ConnectionInformation, Statements);
        Execute(ConnectionInformationForRandomQuestions, [.. RandomQuestionTests.TableStatements]);
    }

    [AssemblyCleanup]
    public static void Drop()
    {
        if (Server is not null)
        {
            Execute($"{Server};Database=postgres", $"DROP DATABASE \"{Name}\"", $"DROP DATABASE \"{NameForRandomQuestions}\"");
        }
    }

    private static string ConnectTo(string database)
    {
        if (Server is null)
        {
            Assert.Inconclusive($"No PostgreSQL to test with. Set {ServerVariable}.");
        }

        return $"{Server};Database={database}";
    }

    private static readonly string[] Statements =
    [
        """CREATE TABLE "ScOWL Note" ("Id" int, "Written" varchar(40))""",
        """INSERT INTO "ScOWL Note" VALUES (1, '2026-01-01 00:00:00'), (2, '2026-01-31T14:30:00'), (3, '2026-02-01 00:00:00'), (4, 'soon'), (5, '2026-01-01T02:00:00+02:00'), (6, '2025-12-31 23:59:59.25Z')""",
        """CREATE TABLE "ScOWL Thing" ("Id" int PRIMARY KEY, "Name" text, "Price" numeric(9,2), "Size" float8, "IsOpen" boolean, "Day" date, "At" timestamp)""",
        """
        INSERT INTO "ScOWL Thing" VALUES
            (1, 'Käse ''n'' "Co"', 1.50, 0.5, true, '2025-01-02', '2025-01-02T03:04:05'),
            (2, NULL, 20, 2, false, '2025-02-03', '2025-02-03'),
            (3, repeat('x', 10000), 300.25, -1, true, '2025-03-04', '2025-03-04')
        """,

        .. ProviderContractTests.CreateTablesWithKeys(),
        "CREATE TABLE Keys (whole int, words varchar(40), id uuid)",
        "INSERT INTO Keys VALUES (1, 'x', '6f9619ff-8b86-d011-b42d-00c04fc964ff'), (2, '2', '00000000-0000-0000-0000-000000000000')",

        // The part of AdventureWorks that Samples/AdventureWorks describes. Without quotes, PostgreSQL makes every name small.
        "CREATE SCHEMA Person",
        "CREATE SCHEMA Sales",
        "CREATE TABLE Person.Address (Word varchar(10))",
        "INSERT INTO Person.Address VALUES ('schema')",
        """CREATE TABLE "person.address" (Word varchar(10))""",
        """INSERT INTO "person.address" VALUES ('whole')""",
        "CREATE TABLE Person.Person (BusinessEntityID int PRIMARY KEY, FirstName varchar(50) NOT NULL, LastName varchar(50) NOT NULL)",
        "CREATE TABLE Sales.Store (BusinessEntityID int PRIMARY KEY, Name varchar(50) NOT NULL)",
        "CREATE TABLE Sales.Customer (CustomerID int PRIMARY KEY, PersonID int NULL, StoreID int NULL)",
        "CREATE TABLE Sales.SalesOrderHeader (SalesOrderID int PRIMARY KEY, OrderDate timestamp NOT NULL, CustomerID int NOT NULL, TotalDue numeric NOT NULL)",
        "INSERT INTO Person.Person VALUES (1, 'Jürgen', 'Müller'), (2, 'Pat', 'O''Brien, Jr')",
        "INSERT INTO Sales.Store VALUES (10, 'Bike World')",
        "INSERT INTO Sales.Customer VALUES (100, 1, NULL), (101, NULL, 10), (102, 2, 10)",
        "INSERT INTO Sales.SalesOrderHeader VALUES (1000, '2025-01-02T03:04:05', 100, 50.25), (1001, '2025-02-01', 101, 900), (1002, '2025-03-01', 102, 120.5)",
        "CREATE MATERIALIZED VIEW Sales.BigOrder AS SELECT * FROM Sales.SalesOrderHeader WHERE TotalDue > 100",
    ];

    private static void Execute(string connectionInformation, params string[] statements)
    {
        using PostgreSqlConnection connection = PostgreSqlConnection.Open(PostgreSqlProvider.ReadSettings(connectionInformation), isReadOnly: false);
        foreach (string statement in statements)
        {
            _ = connection.Query(statement, [], CancellationToken.None).Count();
        }
    }
}
