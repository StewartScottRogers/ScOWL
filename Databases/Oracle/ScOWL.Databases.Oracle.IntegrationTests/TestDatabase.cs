using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Odbc;

namespace ScOWL.Databases.Oracle;

/// <summary>
/// Users with tables of their own that these tests create and drop afterwards, on the server in the environment variable
/// SCOWL_TEST_ORACLE, such as <c>Host=localhost;Database=FREEPDB1;Username=system;Password=secret</c>.
/// </summary>
internal static class TestDatabase
{
    private const string Variable = "SCOWL_TEST_ORACLE";
    private const string CreateTable = "CREATE TABLE ";

    private static readonly string[] Statements =
    [
        """CREATE TABLE "ScOWL Note" ("Id" NUMBER(10), "Written" VARCHAR2(40))""",
        """INSERT INTO "ScOWL Note" VALUES (1, '2026-01-01 00:00:00'), (2, '2026-01-31T14:30:00'), (3, '2026-02-01 00:00:00'), (4, 'soon'), (5, '2026-01-01T02:00:00+02:00'), (6, '2025-12-31 23:59:59.25Z')""",
        """CREATE TABLE "ScOWL Thing" ("Id" NUMBER(10) PRIMARY KEY, "Name" CLOB, "Price" NUMBER(9,2), "Size" BINARY_DOUBLE, "IsOpen" BOOLEAN, "Day" DATE, "At" TIMESTAMP)""",
        """INSERT INTO "ScOWL Thing" VALUES (1, 'Käse ''n'' "Co"', 1.50, 0.5, TRUE, DATE '2025-01-02', TIMESTAMP '2025-01-02 03:04:05')""",
        """INSERT INTO "ScOWL Thing" VALUES (2, NULL, 20, 2, FALSE, DATE '2025-02-03', TIMESTAMP '2025-02-03 00:00:00')""",
        """INSERT INTO "ScOWL Thing" VALUES (3, TO_CLOB(RPAD('x', 4000, 'x')) || RPAD('x', 4000, 'x') || RPAD('x', 2000, 'x'), 300.25, -1, TRUE, DATE '2025-03-04', TIMESTAMP '2025-03-04 00:00:00')""",
        .. ProviderContractTests.CreateTablesWithKeys(),
        "CREATE TABLE Link (Whole NUMBER(19), Words VARCHAR2(40), Portion NUMBER(5,2), Moment TIMESTAMP, Exact TIMESTAMP WITH TIME ZONE, Story CLOB, Truth BOOLEAN, Day DATE)",
        "INSERT INTO Link VALUES (0, 'x', 0, TIMESTAMP '2025-01-02 03:04:05.25', TIMESTAMP '2025-01-02 05:04:05.25 +02:00', 'same', TRUE, DATE '2025-01-02')",
        "INSERT INTO Link VALUES (9007199254740993, '7b', 1.5, TIMESTAMP '2025-01-02 03:04:06', TIMESTAMP '2025-01-02 03:04:06 +00:00', 'same', FALSE, TO_DATE('2025-01-02 03:04:05', 'YYYY-MM-DD HH24:MI:SS'))",
        "CREATE TABLE Space (Id INTEGER, Word VARCHAR2(10), Letters CHAR(5))",
        "INSERT INTO Space VALUES (1, 'a', 'a')",
        "INSERT INTO Space VALUES (2, 'a ', 'b')",
        "CREATE TABLE Blank (Id INTEGER, Word VARCHAR2(10), Story CLOB)",
        "INSERT INTO Blank VALUES (1, '', EMPTY_CLOB())",
        "INSERT INTO Blank VALUES (2, 'a', 'a')",
    ];

    // A user is also the name of its own tables. Nobody can sign in with this password after the tests.
    private static readonly string Name = $"SCOWL_{Guid.NewGuid():N}".ToUpperInvariant();
    private static readonly string NameForRandomQuestions = $"{Name}_R";
    private static readonly string Password = $"P{Guid.NewGuid():N}";

    /// <summary>Gets what is needed to connect. Without a server, the test is reported as skipped.</summary>
    internal static string ConnectionInformation => ConnectAs(Name);

    /// <summary>Gets what is needed to connect to the tables for random questions.</summary>
    internal static string ConnectionInformationForRandomQuestions => ConnectAs(NameForRandomQuestions);

    private static string? Server { get; } = Environment.GetEnvironmentVariable(Variable);

    internal static void Create()
    {
        if (Server is not null)
        {
            Create(Name, Statements);
            Create(NameForRandomQuestions, RandomQuestionTests.TableStatements);
        }
    }

    internal static void Drop()
    {
        if (Server is not null)
        {
            // The driver manager keeps closed connections for a while, and Oracle drops no user that has one.
            Execute(Server, [$"""
                BEGIN
                    FOR s IN (SELECT sid, serial# AS num FROM v$session WHERE username IN ('{Name}', '{NameForRandomQuestions}')) LOOP
                        BEGIN
                            EXECUTE IMMEDIATE 'ALTER SYSTEM KILL SESSION ''' || s.sid || ',' || s.num || ''' IMMEDIATE';
                        EXCEPTION
                            WHEN OTHERS THEN NULL; -- It has gone by itself. If not, the user cannot be dropped below.
                        END;
                    END LOOP;
                END;
                """]);
            Drop(Name);
            Drop(NameForRandomQuestions);
        }
    }

    // The server needs a moment to notice that the connections have gone.
    private static void Drop(string user) => Repeat(() => Execute(Server!, [$"DROP USER {user} CASCADE"]));

    private static void Repeat(Action action)
    {
        const int MostAttempts = 100;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (DatabaseException) when (attempt < MostAttempts)
            {
                Thread.Sleep(100);
            }
        }
    }

    // The last of two equal settings counts.
    private static string ConnectAs(string user)
    {
        if (Server is null)
        {
            Assert.Inconclusive($"No server to test with. Set {Variable}.");
        }

        return $"{Server};Username={user};Password={Password}";
    }

    private static void Create(string user, IEnumerable<string> statements)
    {
        Execute(Server!, [$"CREATE USER {user} IDENTIFIED BY \"{Password}\" QUOTA UNLIMITED ON USERS", $"GRANT CREATE SESSION, CREATE TABLE TO {user}"]);
        Execute(ConnectAs(user), statements);

        // For a few seconds, a transaction that only reads cannot look at a table that was made just before.
        string[] tables = [.. statements.Where(statement => statement.StartsWith(CreateTable, StringComparison.Ordinal)).Select(statement => statement[CreateTable.Length..statement.IndexOf(" (", StringComparison.Ordinal)])];
        Repeat(() =>
        {
            using OdbcConnection connection = OracleProvider.Connect(ConnectAs(user), isReadOnly: true);
            foreach (string table in tables)
            {
                _ = connection.Query($"SELECT COUNT(*) FROM {table}", [], CancellationToken.None).Count();
            }
        });
    }

    private static void Execute(string connectionInformation, IEnumerable<string> statements)
    {
        using OdbcConnection connection = OracleProvider.Connect(connectionInformation, isReadOnly: false);
        foreach (string statement in statements)
        {
            connection.Execute(statement);
        }
    }
}
