using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Odbc;

namespace ScOWL.Databases.SqlServer;

/// <summary>
/// A database that these tests create for themselves and drop afterwards. The server is the one in the environment
/// variable SCOWL_TEST_SQLSERVER, such as <c>Server=myserver;UID=me;PWD=secret</c>, or else LocalDB on Windows.
/// </summary>
[TestClass]
public static class TestDatabase
{
    private const string ServerVariable = "SCOWL_TEST_SQLSERVER";
    private const string LocalDatabase = @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=yes";

    private static readonly string Name = $"ScOWL_Tests_{Guid.NewGuid():N}";

    // SPARQL tells A from a. SQL Server does not, unless a database asks for it, so the random questions get one that does.
    private const string Exact = "COLLATE Latin1_General_100_BIN2";

    private static readonly string NameForRandomQuestions = $"{Name}_Random";
    private static string? _whyMissing;

    internal static string Server { get; } = Environment.GetEnvironmentVariable(ServerVariable) ?? LocalDatabase;

    /// <summary>Gets what is needed to connect. Without a server, the test is reported as skipped.</summary>
    internal static string ConnectionInformation => ConnectTo(Name);

    /// <summary>Gets what is needed to connect to the database for random questions.</summary>
    internal static string ConnectionInformationForRandomQuestions => ConnectTo(NameForRandomQuestions);

    [AssemblyInitialize]
    public static void Create(TestContext context)
    {
        try
        {
            Execute(Server, $"CREATE DATABASE [{Name}]");
            Execute(Server, $"CREATE DATABASE [{NameForRandomQuestions}] {Exact}");
        }
        catch (DatabaseException exception) when (Environment.GetEnvironmentVariable(ServerVariable) is null)
        {
            _whyMissing = exception.Message;
            return;
        }

        foreach (string statement in Statements)
        {
            Execute(ConnectionInformation, statement);
        }

        foreach (string statement in RandomQuestionTests.TableStatements)
        {
            Execute(ConnectionInformationForRandomQuestions, statement);
        }
    }

    [AssemblyCleanup]
    public static void Drop()
    {
        if (_whyMissing is not null)
        {
            return;
        }

        foreach (string name in new[] { Name, NameForRandomQuestions })
        {
            Execute(Server, $"ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]");
        }
    }

    private static string ConnectTo(string database)
    {
        if (_whyMissing is not null)
        {
            Assert.Inconclusive($"No SQL Server to test with. Set {ServerVariable}. {_whyMissing}");
        }

        return $"{Server};Database={database}";
    }

    private static readonly string[] Statements =
    [
        "CREATE TABLE [ScOWL Note] (Id int, Written varchar(40))",
        "INSERT [ScOWL Note] VALUES (1, '2026-01-01 00:00:00'), (2, '2026-01-31T14:30:00'), (3, '2026-02-01 00:00:00'), (4, 'soon'), (5, '2026-01-01T02:00:00+02:00'), (6, '2025-12-31 23:59:59.25Z')",
        "CREATE TABLE [ScOWL Thing] (Id int PRIMARY KEY, Name nvarchar(max) NULL, Price decimal(9,2), Size float, IsOpen bit, Day date, At datetime2)",
        """
        INSERT [ScOWL Thing] VALUES
            (1, N'Käse ''n'' "Co"', 1.50, 0.5, 1, '2025-01-02', '2025-01-02T03:04:05'),
            (2, NULL, 20, 2, 0, '2025-02-03', '2025-02-03'),
            (3, REPLICATE(CONVERT(nvarchar(max), N'x'), 10000), 300.25, -1, 1, '2025-03-04', '2025-03-04')
        """,
        .. ProviderContractTests.CreateTablesWithKeys('[', ']'),
        "CREATE TABLE Marked (Mark uniqueidentifier, Name varchar(10))",
        "INSERT Marked VALUES ('6F9619FF-8B86-D011-B42D-00C04FC964FF', 'dbo')",
        "CREATE SYNONYM Renamed FOR Marked",
        "CREATE SCHEMA Person",
        "CREATE SCHEMA Sales",
        "CREATE TABLE Person.Address (Word varchar(10))",
        "INSERT Person.Address VALUES ('schema')",
        "CREATE TABLE [Person.Address] (Word varchar(10))",
        "INSERT [Person.Address] VALUES ('whole')",

        // The part of AdventureWorks that Samples/AdventureWorks describes, with rows of our own.
        "CREATE TABLE Person.Person (BusinessEntityID int PRIMARY KEY, FirstName nvarchar(50) NOT NULL, LastName nvarchar(50) NOT NULL)",
        "CREATE TABLE Sales.Store (BusinessEntityID int PRIMARY KEY, Name nvarchar(50) NOT NULL)",
        "CREATE TABLE Sales.Customer (CustomerID int PRIMARY KEY, PersonID int NULL, StoreID int NULL)",
        "CREATE TABLE Sales.SalesOrderHeader (SalesOrderID int PRIMARY KEY, OrderDate datetime NOT NULL, CustomerID int NOT NULL, TotalDue money NOT NULL)",
        "INSERT Person.Person VALUES (1, N'Jürgen', N'Müller'), (2, N'Pat', N'O''Brien, Jr')",
        "INSERT Sales.Store VALUES (10, N'Bike World')",
        "INSERT Sales.Customer VALUES (100, 1, NULL), (101, NULL, 10), (102, 2, 10)",
        "INSERT Sales.SalesOrderHeader VALUES (1000, '2025-01-02T03:04:05', 100, 50.25), (1001, '2025-02-01', 101, 900), (1002, '2025-03-01', 102, 120.5)",
    ];

    private static void Execute(string connectionInformation, string sql)
    {
        string connectionString = SqlServerProvider.CompleteConnectionString(connectionInformation, OdbcConnection.ReadDriverNames);
        using OdbcConnection connection = OdbcConnection.Open(connectionString, isReadOnly: false);
        connection.Execute(sql);
    }
}
