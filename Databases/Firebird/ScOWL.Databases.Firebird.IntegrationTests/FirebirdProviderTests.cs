using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Firebird;

[TestClass]
public sealed class FirebirdProviderTests : ProviderContractTests
{
    protected override bool ConvertsTexts => false;

    protected override IDatabaseProvider Provider { get; } = new FirebirdProvider();

    protected override string ConnectionInformation => TestDatabase.ConnectionInformation;

    [TestMethod]
    [DataRow("Password=hunter2")]
    [DataRow("Username=nobody")]
    public void Open_WrongUserOrPassword_FailsWithoutRepeatingIt(string setting)
    {
        // The last of two equal settings counts.
        DatabaseException exception = Assert.ThrowsExactly<DatabaseException>(() => Provider.Open($"{ConnectionInformation};{setting}"));

        Assert.Contains("password", exception.Message);
        Assert.DoesNotContain("hunter2", exception.Message);
    }

    [TestMethod]
    public void Open_MissingDatabase_Fails() =>
        Assert.Contains("cannot open the file", Assert.ThrowsExactly<DatabaseException>(() => Provider.Open($"{ConnectionInformation};Database=/tmp/scowl_missing.fdb")).Message);

    // Firebird tells for itself how this connection is encrypted.
    [TestMethod]
    [DataRow("prefer")]
    [DataRow("require")]
    [DataRow("verify-full")]
    public void Open_UnlessToldOtherwise_IsEncrypted(string mode)
    {
        using FirebirdConnection connection = FirebirdConnection.Open(FirebirdProvider.ReadSettings($"{ConnectionInformation};SslMode={mode}"), isReadOnly: true);

        Assert.StartsWith("ChaCha", (string)One(connection, "SELECT RDB$GET_CONTEXT('SYSTEM', 'WIRE_CRYPT_PLUGIN') FROM RDB$DATABASE")!);
    }

    [TestMethod]
    public void Open_ReadOnly_FirebirdItselfRefusesToWrite()
    {
        using FirebirdConnection connection = TestDatabase.Open();

        foreach (string change in new[] { "DELETE FROM Link", "CREATE TABLE Other (Id INTEGER)" })
        {
            Assert.Contains("read-only", Assert.ThrowsExactly<DatabaseException>(() => Run(connection, change)).Message);
        }

        Assert.AreEqual(2L, One(connection, "SELECT COUNT(*) FROM Link"));
    }

    [TestMethod]
    public void Query_ManyRows_AllArriveInOrder()
    {
        using FirebirdConnection connection = TestDatabase.Open();

        long[] numbers = connection.Query("WITH RECURSIVE s AS (SELECT 1 AS n FROM RDB$DATABASE UNION ALL SELECT n + 1 FROM s WHERE n < 1000) SELECT n FROM s ORDER BY n", [], CancellationToken.None)
            .Select(row => (long)row[0]!).ToArray();

        Assert.IsTrue(numbers.SequenceEqual(Enumerable.Range(1, 1000).Select(number => (long)number)));
    }

    [TestMethod]
    public void Query_StoppedEarlyOrFailed_LeavesTheConnectionUsable()
    {
        using FirebirdConnection connection = TestDatabase.Open();

        Assert.AreEqual(1L, connection.Query("WITH RECURSIVE s AS (SELECT 1 AS n FROM RDB$DATABASE UNION ALL SELECT n + 1 FROM s WHERE n < 1000) SELECT n FROM s ORDER BY n", [], CancellationToken.None).First()[0]);
        Assert.Contains("NOTHING", Assert.ThrowsExactly<DatabaseException>(() => Run(connection, "SELECT Nothing FROM Link")).Message);
        Assert.ThrowsExactly<DatabaseException>(() => Run(connection, "SELECT 1 / Whole FROM Link"));

        Assert.AreEqual(1L, One(connection, "SELECT 1 FROM RDB$DATABASE"));
    }

    [TestMethod]
    public void Query_SecondQuestionBeforeTheFirstIsRead_IsRefused()
    {
        using FirebirdConnection connection = TestDatabase.Open();

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            connection.Query("SELECT Whole FROM Link", [], CancellationToken.None).SelectMany(_ => connection.Query("SELECT Whole FROM Link", [], CancellationToken.None)).ToArray());
    }

    [TestMethod]
    public void Query_EveryOtherType_HasItsOwnValue()
    {
        using FirebirdConnection connection = TestDatabase.Open();

        object?[] row = connection.Query("""
            SELECT CAST(-300 AS SMALLINT), CAST(170141183460469231731687303715884105727 AS INT128), CAST(12345678901234567890 AS INT128), CAST(0.1 AS FLOAT), CAST(-1.5 AS NUMERIC(4,1)),
                CAST(-12345678901234.5678 AS NUMERIC(38,4)), CAST('2025-01-02 03:04:05.1234 +02:00' AS TIMESTAMP WITH TIME ZONE), CAST('03:04:05.5' AS TIME),
                CAST('ab' AS CHAR(5)), CAST(x'01FF' AS VARCHAR(5) CHARACTER SET OCTETS), CAST(1.25 AS DECFLOAT(34)), CAST('1858-11-16' AS DATE), NULL
            FROM RDB$DATABASE
            """, [], CancellationToken.None).Single();

        object?[] expected =
        [
            -300L, 170141183460469231731687303715884105727.0, 12_345_678_901_234_567_890m, 0.1, -1.5m,
            -12_345_678_901_234.5678m, new DateTime(2025, 1, 2, 1, 4, 5, DateTimeKind.Utc).AddMicroseconds(123_400), "03:04:05.5",
            "ab", new byte[] { 1, 255 }, "1.25", new DateOnly(1858, 11, 16), null,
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

        Assert.AreEqual(DateTimeKind.Utc, ((DateTime)row[6]!).Kind);
    }

    // To Firebird itself, two BLOBs are never the same, and "a" is the same as "a ".
    [TestMethod]
    [DataRow("LINK", "STORY", 1)]
    [DataRow("SPACE", "WORD", 2)]
    public void Run_DifferentTexts_AreToldByEveryLetter(string table, string column, int expected)
    {
        SelectBlock block = new([new TableUse(new TableName(null, table), "t0")], [], [new ColumnSlot(new ColumnReference("t0", column))]);
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        Assert.HasCount(expected, session.Run(new RelationalQuery([block], [new SlotOutput(0)], null, [], true, [], 0, null), CancellationToken.None).ToArray());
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
    [DataRow("Story", "same", 2)]
    [DataRow("Truth", "x", 0)]
    [DataRow("Moment", "x", 0)]
    [DataRow("Moment", "2025-01-02T03:04:05.25", 1)]
    [DataRow("Moment", "2025-01-02T03:04:05.250001", 0)]
    [DataRow("Moment", "2025-01-02T03:04:05.25Z", 1)]
    [DataRow("Moment", "2025-01-02T05:34:05.25+02:30", 1)]
    [DataRow("Moment", "2025-01-02T03:04:05.25+02:00", 0)]
    [DataRow("Exact", "2025-01-02T03:04:05.25", 1)]
    [DataRow("Exact", "2025-01-02T03:04:05.25Z", 1)]
    [DataRow("Exact", "2025-01-01T22:04:05.25-05:00", 1)]
    public void Run_TextFromAnIri_FindsOnlyWhatIsWrittenThatWay(string column, string text, int expected) =>
        Assert.AreEqual(expected, CountLinks(new ColumnOperand(new ColumnReference("t0", column)), new ValueOperand(text)));

    [TestMethod]
    public void Run_NumberBesideAText_IsNoError()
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

    private static object? One(FirebirdConnection connection, string sql) => connection.Query(sql, [], CancellationToken.None).Single()[0];

    private static void Run(FirebirdConnection connection, string sql) => _ = connection.Query(sql, [], CancellationToken.None).Count();
}
