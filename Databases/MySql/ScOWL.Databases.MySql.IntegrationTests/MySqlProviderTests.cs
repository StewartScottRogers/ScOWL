using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.MySql;

[TestClass]
public sealed class MySqlProviderTests : ProviderContractTests
{
    protected override IDatabaseProvider Provider { get; } = new MySqlProvider();

    protected override string ConnectionInformation => TestDatabase.ConnectionInformation;

    [TestMethod]
    public void Open_WrongPassword_FailsWithoutRepeatingIt()
    {
        // The last of two equal settings counts.
        DatabaseException exception = Assert.ThrowsExactly<DatabaseException>(() => Provider.Open(ConnectionInformation + ";Password=hunter2"));

        Assert.Contains("Access denied", exception.Message);
        Assert.DoesNotContain("hunter2", exception.Message);
    }

    [TestMethod]
    [DataRow("disable")]
    [DataRow("require")]
    public void Open_WithAndWithoutEncryption_SignsIn(string mode)
    {
        using IDatabaseSession session = Provider.Open($"{ConnectionInformation};SslMode={mode}");

        Assert.IsNotEmpty(session.ReadColumns());
    }

    // The server remembers a user who signed in once, and then asks for less. Without that memory it wants the password itself.
    [TestMethod]
    [DataRow("caching_sha2_password", "disable")]
    [DataRow("caching_sha2_password", "require")]
    public void Open_UserThatTheServerDoesNotRemember_SignsIn(string kind, string mode)
    {
        string user = $"scowl_{Guid.NewGuid():N}"[..20];
        using MySqlConnection owner = TestDatabase.Open(isReadOnly: false);
        Run(owner, $"CREATE USER '{user}'@'%' IDENTIFIED WITH {kind} BY 'pässword 1'");
        try
        {
            using IDatabaseSession session = Provider.Open($"{ConnectionInformation};Database=information_schema;Username={user};Password=pässword 1;SslMode={mode}");
        }
        finally
        {
            Run(owner, $"DROP USER '{user}'@'%'");
        }
    }

    [TestMethod]
    public void Open_ReadOnly_MySqlItselfRefusesToWrite()
    {
        using MySqlConnection connection = TestDatabase.Open();

        foreach (string change in new[] { "DELETE FROM Link", "CREATE TABLE Other (Id int)" })
        {
            Assert.Contains("READ ONLY", Assert.ThrowsExactly<DatabaseException>(() => Run(connection, change)).Message);
        }

        Assert.AreEqual(2L, One(connection, "SELECT COUNT(*) FROM Link"));
    }

    [TestMethod]
    public void Query_SeveralStatementsAtOnce_AreRefused()
    {
        using MySqlConnection connection = TestDatabase.Open();

        Assert.Contains("syntax", Assert.ThrowsExactly<DatabaseException>(() => Run(connection, "SELECT 1; SELECT 2")).Message);
    }

    [TestMethod]
    public void Query_MoreRowsThanArriveAtOnce_AllArriveInOrder()
    {
        using MySqlConnection connection = TestDatabase.Open();

        long[] numbers = connection.Query("WITH RECURSIVE s AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM s WHERE n < 1000) SELECT n FROM s ORDER BY n", [], CancellationToken.None)
            .Select(row => (long)row[0]!).ToArray();

        Assert.IsTrue(numbers.SequenceEqual(Enumerable.Range(1, 1000).Select(number => (long)number)));
    }

    [TestMethod]
    public void Query_StoppedEarlyOrFailed_LeavesTheConnectionUsable()
    {
        using MySqlConnection connection = TestDatabase.Open();

        Assert.AreEqual(1L, connection.Query("WITH RECURSIVE s AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM s WHERE n < 1000) SELECT n FROM s ORDER BY n", [], CancellationToken.None).First()[0]);
        Assert.ThrowsExactly<DatabaseException>(() => Run(connection, "SELECT Nothing FROM Link"));
        Assert.ThrowsExactly<DatabaseException>(() => Run(connection, "SELECT (SELECT Whole FROM Link) FROM Link"));

        Assert.AreEqual(1L, One(connection, "SELECT 1"));
    }

    [TestMethod]
    public void Query_SecondQuestionBeforeTheFirstIsRead_IsRefused()
    {
        using MySqlConnection connection = TestDatabase.Open();

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            connection.Query("SELECT 1", [], CancellationToken.None).SelectMany(_ => connection.Query("SELECT 2", [], CancellationToken.None)).ToArray());
    }

    [TestMethod]
    public void Query_EveryOtherType_HasItsOwnValue()
    {
        using MySqlConnection connection = TestDatabase.Open(isReadOnly: false);
        Run(connection, """
            CREATE TEMPORARY TABLE Every (a tinyint, b tinyint unsigned, c smallint, d mediumint, e int unsigned, f bigint unsigned, g float, h bit(1), i bit(9),
                j year, k time(3), l timestamp(6), m binary(2), n json, o enum('x', 'y'), p decimal(40, 0), q datetime(6))
            """);
        Run(connection, """
            INSERT INTO Every VALUES (-5, 200, -300, -70000, 4000000000, 18446744073709551615, 0.1, 1, 257,
                2025, '-26:03:04.5', '2025-01-02 03:04:05.123456', x'01FF', '{"a": 1}', 'y', 5, '2025-01-02 03:04:05.5')
            """);

        object?[] row = connection.Query("SELECT * FROM Every", [], CancellationToken.None).Single();

        object[] expected =
        [
            -5L, 200L, -300L, -70_000L, 4_000_000_000L, 18_446_744_073_709_551_615m, 0.1, true, 257L, 2025L, "-26:03:04.5",
            new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc).AddMicroseconds(123_456), new byte[] { 1, 255 }, "{\"a\": 1}", "y", 5m, new DateTime(2025, 1, 2, 3, 4, 5, 500),
        ];
        for (int column = 0; column < expected.Length; column++)
        {
            if (expected[column] is byte[] bytes)
            {
                CollectionAssert.AreEqual(bytes, (byte[])row[column]!);
                continue;
            }

            Assert.AreEqual(expected[column], row[column], $"Column {column}");
        }

        Assert.AreEqual(DateTimeKind.Utc, ((DateTime)row[11]!).Kind);
    }

    [TestMethod]
    [DataRow("Whole", "x", 0)]
    [DataRow("Whole", "00", 0)]
    [DataRow("Whole", "0", 1)]
    [DataRow("Whole", "9007199254740992", 0)]
    [DataRow("Whole", "9007199254740993", 1)]
    [DataRow("Portion", "x", 0)]
    [DataRow("Portion", "1.5", 1)]
    [DataRow("Words", "7b", 1)]
    [DataRow("Words", "7", 0)]
    [DataRow("Moment", "2025-01-02T03:04:05.25Z", 1)]
    public void Run_TextFromAnIri_FindsOnlyWhatIsWrittenThatWay(string column, string text, int expected) =>
        Assert.AreEqual(expected, CountLinks(new ColumnOperand(new ColumnReference("t0", column)), new ValueOperand(text)));

    [TestMethod]
    public void Run_NumberBesideAText_IsNotReadFromItsStart()
    {
        ColumnOperand words = new(new ColumnReference("t0", "Words"));

        Assert.AreEqual(0, CountLinks(words, new ValueOperand(7L)));
        Assert.AreEqual(0, CountLinks(words, new ColumnOperand(new ColumnReference("t0", "Whole"))));
    }

    private int CountLinks(Operand left, Operand right)
    {
        SelectBlock block = new([new TableUse(new TableName(null, "Link"), "t0")], [new Comparison(left, ComparisonOperator.Equal, right)], [new ColumnSlot(new ColumnReference("t0", "Whole"))]);
        using IDatabaseSession session = Provider.Open(ConnectionInformation);
        return session.Run(new RelationalQuery([block], [new SlotOutput(0)], null, [], false, [], 0, null), CancellationToken.None).Count();
    }

    private static object? One(MySqlConnection connection, string sql) => connection.Query(sql, [], CancellationToken.None).Single()[0];

    private static void Run(MySqlConnection connection, string sql) => _ = connection.Query(sql, [], CancellationToken.None).Count();
}
