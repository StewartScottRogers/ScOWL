using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Network;

namespace ScOWL.Databases.MySql;

/// <summary>
/// Databases that these tests create for themselves and drop afterwards, on the servers in the environment variables
/// SCOWL_TEST_MYSQL and SCOWL_TEST_MARIADB, such as <c>Host=localhost;Username=root;Password=secret</c>.
/// </summary>
internal sealed class TestDatabase
{
    private static readonly string[] Statements =
    [
        "CREATE TABLE `ScOWL Note` (Id int, Written varchar(40))",
        "INSERT INTO `ScOWL Note` VALUES (1, '2026-01-01 00:00:00'), (2, '2026-01-31T14:30:00'), (3, '2026-02-01 00:00:00'), (4, 'soon'), (5, '2026-01-01T02:00:00+02:00'), (6, '2025-12-31 23:59:59.25Z')",
        "CREATE TABLE `ScOWL Thing` (Id int PRIMARY KEY, Name text, Price decimal(9,2), Size double, IsOpen boolean, Day date, At datetime)",
        """
        INSERT INTO `ScOWL Thing` VALUES
            (1, 'Käse \'n\' "Co"', 1.50, 0.5, true, '2025-01-02', '2025-01-02 03:04:05'),
            (2, NULL, 20, 2, false, '2025-02-03', '2025-02-03'),
            (3, REPEAT('x', 10000), 300.25, -1, true, '2025-03-04', '2025-03-04')
        """,
        .. ProviderContractTests.CreateTablesWithKeys('`', '`'),
        "CREATE TABLE Link (Whole bigint, Words varchar(40), `Portion` decimal(5,2), Moment timestamp(6))",
        "INSERT INTO Link VALUES (0, 'x', 0, '2025-01-02 03:04:05.25'), (9007199254740993, '7b', 1.5, '2025-01-02 03:04:06')",
    ];

    // Another database on the same server. One of its tables has the name of one in the first.
    private static readonly string[] OtherStatements =
    [
        "CREATE TABLE `ScOWL Thing` (Id int PRIMARY KEY, Extra varchar(10))",
        "CREATE TABLE Elsewhere (Id int PRIMARY KEY, Code varchar(10), IsSet boolean)",
        "INSERT INTO Elsewhere VALUES (1, 'A', true), (2, '7b', false)",
    ];

    private readonly string _variable;
    private readonly bool _isMariaDb;
    private readonly string _binaryCollation;
    private readonly string? _server;
    private readonly string _name = $"scowl_tests_{Guid.NewGuid():N}";

    private TestDatabase(string variable, bool isMariaDb, string binaryCollation)
    {
        _variable = variable;
        _isMariaDb = isMariaDb;
        _binaryCollation = binaryCollation;
        _server = Environment.GetEnvironmentVariable(variable);
    }

    internal static TestDatabase OnMySql { get; } = new("SCOWL_TEST_MYSQL", isMariaDb: false, "utf8mb4_0900_bin");

    internal static TestDatabase OnMariaDb { get; } = new("SCOWL_TEST_MARIADB", isMariaDb: true, "utf8mb4_nopad_bin");

    /// <summary>Gets what is needed to connect. Without a server, the test is reported as skipped.</summary>
    internal string ConnectionInformation => ConnectTo(_name);

    /// <summary>Gets what is needed to connect to the database for random questions.</summary>
    internal string ConnectionInformationForRandomQuestions => ConnectTo($"{_name}_random");

    /// <summary>Gets the name of a database that the connection does not name.</summary>
    internal string OtherName => $"{_name}_other";

    internal MySqlConnection Open(bool isReadOnly = true) => Open(ConnectionInformation, isReadOnly);

    // SPARQL compares and sorts texts by the code of their letters. These servers do so only in a database that asks for it.
    internal void Create()
    {
        if (_server is null)
        {
            return;
        }

        Execute(
            ConnectTo("mysql"),
            $"CREATE DATABASE {_name} CHARACTER SET utf8mb4",
            $"CREATE DATABASE {OtherName} CHARACTER SET utf8mb4",
            $"CREATE DATABASE {_name}_random CHARACTER SET utf8mb4 COLLATE {_binaryCollation}");
        Execute(ConnectionInformation, Statements);
        Execute(ConnectTo(OtherName), OtherStatements);
        Execute(ConnectionInformationForRandomQuestions, [.. RandomQuestionTests.TableStatements]);
    }

    internal void Drop()
    {
        if (_server is not null)
        {
            Execute(ConnectTo("mysql"), $"DROP DATABASE {_name}", $"DROP DATABASE {OtherName}", $"DROP DATABASE {_name}_random");
        }
    }

    private string ConnectTo(string database)
    {
        if (_server is null)
        {
            Assert.Inconclusive($"No server to test with. Set {_variable}.");
        }

        return $"{_server};Database={database}";
    }

    private MySqlConnection Open(string connectionInformation, bool isReadOnly) =>
        MySqlConnection.Open(MySqlProvider.ReadSettings(connectionInformation), _isMariaDb, isReadOnly);

    private void Execute(string connectionInformation, params string[] statements)
    {
        using MySqlConnection connection = Open(connectionInformation, isReadOnly: false);
        foreach (string statement in statements)
        {
            _ = connection.Query(statement, [], CancellationToken.None).Count();
        }
    }
}
