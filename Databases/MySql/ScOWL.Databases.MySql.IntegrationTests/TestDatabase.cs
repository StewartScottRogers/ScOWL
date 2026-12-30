using ScOWL.Databases.Network;

namespace ScOWL.Databases.MySql;

/// <summary>
/// Databases that these tests create for themselves and drop afterwards, on the server in the environment variable
/// SCOWL_TEST_MYSQL, such as <c>Host=localhost;Username=root;Password=secret</c>.
/// </summary>
[TestClass]
public static class TestDatabase
{
    private const string ServerVariable = "SCOWL_TEST_MYSQL";

    private static readonly string? Server = Environment.GetEnvironmentVariable(ServerVariable);
    private static readonly string Name = $"scowl_tests_{Guid.NewGuid():N}";
    private static readonly string NameForRandomQuestions = $"{Name}_random";

    private static readonly string[] Statements =
    [
        "CREATE TABLE `ScOWL Thing` (Id int PRIMARY KEY, Name text, Price decimal(9,2), Size double, IsOpen boolean, Day date, At datetime)",
        """
        INSERT INTO `ScOWL Thing` VALUES
            (1, 'Käse \'n\' "Co"', 1.50, 0.5, true, '2025-01-02', '2025-01-02 03:04:05'),
            (2, NULL, 20, 2, false, '2025-02-03', '2025-02-03'),
            (3, REPEAT('x', 10000), 300.25, -1, true, '2025-03-04', '2025-03-04')
        """,
        "CREATE TABLE Link (Whole bigint, Words varchar(40), Portion decimal(5,2), Moment timestamp(6))",
        "INSERT INTO Link VALUES (0, 'x', 0, '2025-01-02 03:04:05.25'), (9007199254740993, '7b', 1.5, '2025-01-02 03:04:06')",
    ];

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

        // SPARQL compares and sorts texts by the code of their letters. MySQL does so only in a database that asks for it.
        Execute(
            $"{Server};Database=mysql",
            $"CREATE DATABASE {Name} CHARACTER SET utf8mb4",
            $"CREATE DATABASE {NameForRandomQuestions} CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_bin");
        Execute(ConnectionInformation, Statements);
        Execute(ConnectionInformationForRandomQuestions, [.. RandomQuestionTests.TableStatements]);
    }

    [AssemblyCleanup]
    public static void Drop()
    {
        if (Server is not null)
        {
            Execute($"{Server};Database=mysql", $"DROP DATABASE {Name}", $"DROP DATABASE {NameForRandomQuestions}");
        }
    }

    internal static MySqlConnection Open(bool isReadOnly = true) => MySqlConnection.Open(MySqlProvider.ReadSettings(ConnectionInformation), isReadOnly);

    private static string ConnectTo(string database)
    {
        if (Server is null)
        {
            Assert.Inconclusive($"No MySQL to test with. Set {ServerVariable}.");
        }

        return $"{Server};Database={database}";
    }

    private static void Execute(string connectionInformation, params string[] statements)
    {
        using MySqlConnection connection = MySqlConnection.Open(MySqlProvider.ReadSettings(connectionInformation), isReadOnly: false);
        foreach (string statement in statements)
        {
            _ = connection.Query(statement, [], CancellationToken.None).Count();
        }
    }
}
