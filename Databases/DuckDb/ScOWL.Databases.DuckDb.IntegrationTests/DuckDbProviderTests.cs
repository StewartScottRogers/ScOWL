using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.DuckDb;

[TestClass]
public sealed class DuckDbProviderTests : ProviderContractTests
{
    // Making a file takes most of a second, and no test changes it.
    private static readonly Lazy<TestFile> SharedFile = new(() => new TestFile([
        "CREATE TABLE \"ScOWL Note\" (Id INTEGER, Written VARCHAR)",
        "INSERT INTO \"ScOWL Note\" VALUES (1, '2026-01-01 00:00:00'), (2, '2026-01-31T14:30:00'), (3, '2026-02-01 00:00:00'), (4, 'soon'), (5, '2026-01-01T02:00:00+02:00'), (6, '2025-12-31 23:59:59.25Z')",
        "CREATE TABLE \"ScOWL Thing\" (Id INTEGER PRIMARY KEY, Name VARCHAR, Price DECIMAL(9,2), Size DOUBLE, IsOpen BOOLEAN, Day DATE, \"At\" TIMESTAMP)",
        """
        INSERT INTO "ScOWL Thing" VALUES
            (1, 'Käse ''n'' "Co"', 1.50, 0.5, true, '2025-01-02', '2025-01-02 03:04:05'),
            (2, NULL, 20, 2, false, '2025-02-03', '2025-02-03'),
            (3, repeat('x', 10000), 300.25, -1, true, '2025-03-04', '2025-03-04')
        """,
        .. CreateTablesWithKeys(),
        "CREATE SCHEMA Person",
        "CREATE TABLE Person.Address (Word VARCHAR)",
        "INSERT INTO Person.Address VALUES ('schema')",
        "CREATE TABLE \"Person.Address\" (Word VARCHAR)",
        "INSERT INTO \"Person.Address\" VALUES ('whole')",
        "CREATE TABLE Link (Whole BIGINT, Words VARCHAR, Portion DECIMAL(5,2), Moment TIMESTAMP, Exact TIMESTAMPTZ, Mark UUID)",
        """
        INSERT INTO Link VALUES
            (0, 'x', 0, '2025-01-02 03:04:05.25', '2025-01-02 03:04:05.25+00', '00000000-0000-0000-0000-00000000000a'),
            (9007199254740993, '7b', 1.5, '2025-01-02 03:04:06', '2025-01-02 03:04:06+00', NULL)
        """]));

    protected override IDatabaseProvider Provider { get; } = new DuckDbProvider();

    protected override string ConnectionInformation => SharedFile.Value.Path;

    [ClassCleanup]
    public static void DeleteFile()
    {
        if (SharedFile.IsValueCreated)
        {
            SharedFile.Value.Dispose();
        }
    }

    [TestMethod]
    public void Run_NameWithADot_TakesTheTableOfThatSchemaWhenBothAreThere() => Assert.AreEqual("schema", ReadPersonAddress());

    [TestMethod]
    public void Open_MissingFile_FailsAndCreatesNothing()
    {
        string path = ConnectionInformation + ".missing";

        Assert.Contains("does not exist", Assert.ThrowsExactly<DatabaseException>(() => Provider.Open(path)).Message);

        Assert.IsFalse(File.Exists(path));
    }

    [TestMethod]
    public void Open_FileOfAnotherKind_Fails()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, new string('x', 50_000));

            Assert.Contains("not a valid DuckDB database file", Assert.ThrowsExactly<DatabaseException>(() => Provider.Open(path)).Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Open_ReadOnly_DuckDbItselfRefusesToWrite()
    {
        using DuckDbConnection connection = SharedFile.Value.Open();

        foreach (string change in new[] { "DELETE FROM Link", "CREATE TABLE Other (Id INTEGER)" })
        {
            Assert.Contains("read-only", Assert.ThrowsExactly<DatabaseException>(() => Count(connection, change)).Message);
        }

        Assert.AreEqual(2, Count(connection, "SELECT * FROM Link"));
    }

    // To DuckDB, the name of a table can also be the path of a file, and it would read that file.
    [TestMethod]
    public void Run_TableNamedAfterAFile_ReadsNoFile()
    {
        string path = Path.ChangeExtension(ConnectionInformation, ".csv");
        File.WriteAllText(path, "Id\n1\n");
        try
        {
            ColumnReference id = new("t0", "Id");
            RelationalQuery query = new([new SelectBlock([new TableUse(new TableName(null, path), "t0")], [], [new ColumnSlot(id)])], [new SlotOutput(0)], null, [], false, [], 0, null);
            using IDatabaseSession session = Provider.Open(ConnectionInformation);

            Assert.ThrowsExactly<DatabaseException>(() => session.Run(query, CancellationToken.None).ToArray());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Query_ManyRows_AllArriveInOrder()
    {
        using DuckDbConnection connection = SharedFile.Value.Open();

        long[] numbers = connection.Query("SELECT i FROM range(10000) AS r(i) ORDER BY i", [], CancellationToken.None).Select(row => (long)row[0]!).ToArray();

        Assert.IsTrue(numbers.SequenceEqual(Enumerable.Range(0, 10_000).Select(number => (long)number)));
    }

    [TestMethod]
    public void Query_StoppedEarlyOrFailed_LeavesTheConnectionUsable()
    {
        using DuckDbConnection connection = SharedFile.Value.Open();

        Assert.AreEqual(0L, connection.Query("SELECT i FROM range(100000) AS r(i) ORDER BY i", [], CancellationToken.None).First()[0]);
        Assert.ThrowsExactly<DatabaseException>(() => Count(connection, "SELECT Nothing FROM Link"));
        Assert.ThrowsExactly<DatabaseException>(() => Count(connection, "SELECT CAST(Words AS INTEGER) FROM Link"));

        Assert.AreEqual(1, Count(connection, "SELECT 1"));
    }

    [TestMethod]
    public void Query_EveryOtherType_HasItsOwnValue()
    {
        using DuckDbConnection connection = SharedFile.Value.Open();

        object?[] row = connection.Query("""
            SELECT (-5)::TINYINT, 200::UTINYINT, (-300)::SMALLINT, 60000::USMALLINT, 4000000000::UINTEGER, 18446744073709551615::UBIGINT, (-7)::HUGEINT,
                0.1::FLOAT, (-1.5)::DECIMAL(4,1), 12345678901234.5678::DECIMAL(38,4), '2025-01-02 03:04:05.123456+00'::TIMESTAMPTZ, '2025-01-02 03:04:05.5'::TIMESTAMP_MS,
                '\x01\xFF'::BLOB, [1, 2], TIME '03:04:05', '00000000-0000-0000-0000-00000000000a'::UUID, 'y'::ENUM('x', 'y'), 'infinity'::DATE, NULL
            """, [], CancellationToken.None).Single();

        object?[] expected =
        [
            -5L, 200L, -300L, 60_000L, 4_000_000_000L, 18_446_744_073_709_551_615m, -7L, 0.1, -1.5m, 12_345_678_901_234.5678m,
            new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc).AddMicroseconds(123_456), new DateTime(2025, 1, 2, 3, 4, 5, 500), new byte[] { 1, 255 },
            "[1, 2]", "03:04:05", "00000000-0000-0000-0000-00000000000a", "y", "infinity", null,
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

        Assert.AreEqual(DateTimeKind.Utc, ((DateTime)row[10]!).Kind);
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
    [DataRow("Mark", "00000000-0000-0000-0000-00000000000a", 1)]
    [DataRow("Mark", "x", 0)]
    [DataRow("Moment", "x", 0)]
    [DataRow("Moment", "2025-01-02T03:04:05.25", 1)]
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

    private static int Count(DuckDbConnection connection, string sql) => connection.Query(sql, [], CancellationToken.None).Count();
}
