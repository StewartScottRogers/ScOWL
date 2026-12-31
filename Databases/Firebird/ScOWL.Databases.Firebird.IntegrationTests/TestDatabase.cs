using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Firebird;

/// <summary>
/// Databases that these tests create for themselves and drop afterwards, on the server in the environment variable
/// SCOWL_TEST_FIREBIRD, such as <c>Host=localhost;Username=SYSDBA;Password=secret</c>. The server must run on Linux.
/// </summary>
internal static class TestDatabase
{
    private const string Variable = "SCOWL_TEST_FIREBIRD";

    private static readonly string[] Statements =
    [
        """CREATE TABLE "ScOWL Note" ("Id" INTEGER, "Written" VARCHAR(40))""",
        """INSERT INTO "ScOWL Note" VALUES (1, '2026-01-01 00:00:00')""",
        """INSERT INTO "ScOWL Note" VALUES (2, '2026-01-31T14:30:00')""",
        """INSERT INTO "ScOWL Note" VALUES (3, '2026-02-01 00:00:00')""",
        """INSERT INTO "ScOWL Note" VALUES (4, 'soon')""",
        """INSERT INTO "ScOWL Note" VALUES (5, '2026-01-01T02:00:00+02:00')""",
        """INSERT INTO "ScOWL Note" VALUES (6, '2025-12-31 23:59:59.25Z')""",
        """CREATE TABLE "ScOWL Thing" ("Id" INTEGER PRIMARY KEY, "Name" BLOB SUB_TYPE TEXT, "Price" DECIMAL(9,2), "Size" DOUBLE PRECISION, "IsOpen" BOOLEAN, "Day" DATE, "At" TIMESTAMP)""",
        """INSERT INTO "ScOWL Thing" VALUES (1, 'Käse ''n'' "Co"', 1.50, 0.5, TRUE, '2025-01-02', '2025-01-02 03:04:05')""",
        """INSERT INTO "ScOWL Thing" VALUES (2, NULL, 20, 2, FALSE, '2025-02-03', '2025-02-03')""",
        """INSERT INTO "ScOWL Thing" VALUES (3, CAST(RPAD('x', 5000, 'x') AS BLOB SUB_TYPE TEXT) || RPAD('x', 5000, 'x'), 300.25, -1, TRUE, '2025-03-04', '2025-03-04')""",
        .. ProviderContractTests.CreateTablesWithKeys(),
        "CREATE TABLE Link (Whole BIGINT, Words VARCHAR(40), Portion NUMERIC(5,2), Moment TIMESTAMP, Exact TIMESTAMP WITH TIME ZONE, Story BLOB SUB_TYPE TEXT, Truth BOOLEAN)",
        "INSERT INTO Link VALUES (0, 'x', 0, '2025-01-02 03:04:05.25', '2025-01-02 05:04:05.25 +02:00', 'same', TRUE)",
        "INSERT INTO Link VALUES (9007199254740993, '7b', 1.5, '2025-01-02 03:04:06', '2025-01-02 03:04:06 UTC', 'same', FALSE)",
        "CREATE TABLE Space (Id INTEGER, Word VARCHAR(10), Letters CHAR(5))",
        "INSERT INTO Space VALUES (1, 'a', 'a')",
        "INSERT INTO Space VALUES (2, 'a ', 'b')",
    ];

    private static readonly string Name = $"/tmp/scowl_tests_{Guid.NewGuid():N}";

    /// <summary>Gets what is needed to connect. Without a server, the test is reported as skipped.</summary>
    internal static string ConnectionInformation => ConnectTo($"{Name}.fdb");

    /// <summary>Gets what is needed to connect to the database for random questions.</summary>
    internal static string ConnectionInformationForRandomQuestions => ConnectTo($"{Name}_random.fdb");

    private static string? Server { get; } = Environment.GetEnvironmentVariable(Variable);

    internal static FirebirdConnection Open(bool isReadOnly = true) => FirebirdConnection.Open(FirebirdProvider.ReadSettings(ConnectionInformation), isReadOnly);

    internal static void Create()
    {
        if (Server is not null)
        {
            Create(ConnectionInformation, Statements);
            Create(ConnectionInformationForRandomQuestions, RandomQuestionTests.TableStatements);
        }
    }

    internal static void Drop()
    {
        if (Server is not null)
        {
            Drop(ConnectionInformation);
            Drop(ConnectionInformationForRandomQuestions);
        }
    }

    private static string ConnectTo(string database)
    {
        if (Server is null)
        {
            Assert.Inconclusive($"No server to test with. Set {Variable}.");
        }

        return $"{Server};Database={database}";
    }

    private static void Create(string connectionInformation, IEnumerable<string> statements)
    {
        using FirebirdConnection connection = FirebirdConnection.Open(FirebirdProvider.ReadSettings(connectionInformation), isReadOnly: false, isNew: true);
        foreach (string statement in statements)
        {
            _ = connection.Query(statement, [], CancellationToken.None).Count();
        }
    }

    // The server needs a moment to notice that the last tests have gone.
    private static void Drop(string connectionInformation)
    {
        const int MostAttempts = 20;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                using FirebirdConnection connection = FirebirdConnection.Open(FirebirdProvider.ReadSettings(connectionInformation), isReadOnly: false);
                connection.Drop();
                return;
            }
            catch (DatabaseException) when (attempt < MostAttempts)
            {
                Thread.Sleep(100);
            }
        }
    }
}
