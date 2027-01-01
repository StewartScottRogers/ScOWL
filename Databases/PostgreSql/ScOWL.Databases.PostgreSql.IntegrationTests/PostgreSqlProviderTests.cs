using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.PostgreSql;

[TestClass]
public sealed class PostgreSqlProviderTests : ProviderContractTests
{
    protected override IDatabaseProvider Provider { get; } = new PostgreSqlProvider();

    protected override string ConnectionInformation => TestDatabase.ConnectionInformation;

    [TestMethod]
    public void Run_NameWithADot_TakesTheTableOfThatSchemaWhenBothAreThere() => Assert.AreEqual("schema", ReadPersonAddress());

    [TestMethod]
    public void Open_WrongPassword_FailsWithoutRepeatingIt()
    {
        // The last of two equal settings counts.
        DatabaseException exception = Assert.ThrowsExactly<DatabaseException>(() => Provider.Open(ConnectionInformation + ";Password=hunter2"));

        Assert.Contains("password authentication failed", exception.Message);
        Assert.DoesNotContain("hunter2", exception.Message);
    }

    [TestMethod]
    public void Open_ServerWithoutEncryption_IsRefusedWhenEncryptionIsAskedFor()
    {
        using PostgreSqlConnection connection = OpenConnection();
        if ((string)connection.Query("SHOW ssl", [], CancellationToken.None).Single()[0]! == "on")
        {
            Assert.Inconclusive("This server encrypts.");
        }

        Assert.Contains("does not encrypt", Assert.ThrowsExactly<DatabaseException>(() => Provider.Open(ConnectionInformation + ";SslMode=require")).Message);
    }

    [TestMethod]
    public void Open_ReadOnly_PostgreSqlItselfRefusesToWrite()
    {
        using PostgreSqlConnection connection = OpenConnection();

        DatabaseException exception = Assert.ThrowsExactly<DatabaseException>(() => connection.Query("DELETE FROM Sales.Store", [], CancellationToken.None).ToArray());

        Assert.Contains("read-only", exception.Message);
        Assert.AreEqual(1L, connection.Query("SELECT count(*) FROM Sales.Store", [], CancellationToken.None).Single()[0]);
    }

    [TestMethod]
    public void Query_MoreRowsThanArriveAtOnce_AllArriveInOrder()
    {
        using PostgreSqlConnection connection = OpenConnection();

        long[] numbers = connection.Query("SELECT n FROM generate_series(1, 2000) AS n", [], CancellationToken.None).Select(row => (long)row[0]!).ToArray();

        Assert.IsTrue(numbers.SequenceEqual(Enumerable.Range(1, 2000).Select(number => (long)number)));
    }

    [TestMethod]
    public void Query_FailureHalfway_LeavesTheConnectionUsable()
    {
        using PostgreSqlConnection connection = OpenConnection();

        Assert.ThrowsExactly<DatabaseException>(() => connection.Query("SELECT 1 / (700 - n) FROM generate_series(1, 2000) AS n", [], CancellationToken.None).ToArray());

        Assert.AreEqual(1L, connection.Query("SELECT 1", [], CancellationToken.None).Single()[0]);
    }

    [TestMethod]
    public void Query_SecondQuestionBeforeTheFirstIsRead_IsRefused()
    {
        using PostgreSqlConnection connection = OpenConnection();

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            connection.Query("SELECT 1", [], CancellationToken.None).SelectMany(_ => connection.Query("SELECT 2", [], CancellationToken.None)).ToArray());
    }

    [TestMethod]
    public void Query_EveryOtherType_HasItsOwnValue()
    {
        const string Sql = """
            SELECT 7::smallint, 8::bigint, 1.5::real, 'NaN'::numeric, 'infinity'::float8, 1234.5::money, (-2)::money, '\x01ff'::bytea, ''::bytea,
                '2025-01-02 03:04:05.123456+02'::timestamptz, 'infinity'::date, '{"a": 1}'::jsonb, 0.1::float8, 1e40::numeric
            """;
        using PostgreSqlConnection connection = OpenConnection();

        object?[] row = connection.Query(Sql, [], CancellationToken.None).Single();

        object[] expected = [7L, 8L, 1.5, double.NaN, double.PositiveInfinity, 1234.5m, -2m];
        CollectionAssert.AreEqual(expected, row[..7]);
        CollectionAssert.AreEqual(new byte[] { 1, 255 }, (byte[])row[7]!);
        Assert.IsEmpty((byte[])row[8]!);
        object[] others = [new DateTime(2025, 1, 2, 1, 4, 5, DateTimeKind.Utc).AddMicroseconds(123_456), "infinity", "{\"a\": 1}", 0.1, 1e40];
        CollectionAssert.AreEqual(others, row[9..]);
    }

    [TestMethod]
    public void Run_NumberWithAFractionAgainstWholeNumbers_IsCompared()
    {
        TableUse thing = new(new TableName(null, "scowl thing"), "t0");
        Comparison isLarger = new(new ColumnOperand(new ColumnReference("t0", "id")), ComparisonOperator.Greater, new ValueOperand(1.5m));
        RelationalQuery query = new([new SelectBlock([thing], [isLarger], [new ColumnSlot(new ColumnReference("t0", "ID"))])], [new SlotOutput(0)], null, [], false, [], 0, null);
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        Assert.HasCount(2, session.Run(query, CancellationToken.None));
    }

    [TestMethod]
    [DataRow("whole", "abc", "")]
    [DataRow("whole", "2", "2")]
    [DataRow("whole", "02", "")]
    [DataRow("whole", "99999999999999999999", "")]
    [DataRow("whole", "9999999999", "")]
    [DataRow("whole", "6f9619ff-8b86-d011-b42d-00c04fc964ff", "")]
    [DataRow("words", "2", "2")]
    [DataRow("words", 2L, "2")]
    [DataRow("words", "6f9619ff-8b86-d011-b42d-00c04fc964ff", "")]
    [DataRow("id", "6f9619ff-8b86-d011-b42d-00c04fc964ff", "1")]
    [DataRow("id", "6F9619FF-8B86-D011-B42D-00C04FC964FF", "")]
    [DataRow("id", "abc", "")]
    [DataRow("id", "2", "")]
    public void Run_KeyFromAnIri_MatchesOrDoesNotButNeverFails(string column, object value, string expected)
    {
        Assert.AreEqual(expected, FindKeys(new ColumnOperand(new ColumnReference("t0", column)), ComparisonOperator.Equal, new ValueOperand(value)));
    }

    [TestMethod]
    public void Run_KeysOfDifferentTypes_AreCompared()
    {
        ColumnOperand whole = new(new ColumnReference("t0", "whole"));
        ColumnOperand words = new(new ColumnReference("t0", "words"));

        Assert.AreEqual("2", FindKeys(whole, ComparisonOperator.Equal, words));
        Assert.AreEqual("1", FindKeys(words, ComparisonOperator.NotEqual, whole));

        // As texts, 10 would come before 9.
        Assert.ThrowsExactly<DatabaseException>(() => FindKeys(whole, ComparisonOperator.Less, words));
    }

    [TestMethod]
    public void ReadColumns_LeavesOutTheSystemAndHasMaterializedViews()
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        string[] tables = session.ReadColumns().Select(column => column.Table.ToString()).Distinct().ToArray();

        Assert.Contains("sales.bigorder", tables);
        Assert.IsFalse(tables.Any(table => table.StartsWith("pg_", StringComparison.Ordinal) || table.StartsWith("information_schema", StringComparison.Ordinal)));
    }

    private string FindKeys(Operand left, ComparisonOperator comparison, Operand right)
    {
        SelectBlock block = new([new TableUse(new TableName(null, "Keys"), "t0")], [new Comparison(left, comparison, right, AreKeys: right is ValueOperand)], [new ColumnSlot(new ColumnReference("t0", "whole"))]);
        using IDatabaseSession session = Provider.Open(ConnectionInformation);
        return string.Join(' ', session.Run(new RelationalQuery([block], [new SlotOutput(0)], null, [], false, [], 0, null), CancellationToken.None).Select(row => row[0]));
    }

    private static PostgreSqlConnection OpenConnection() => PostgreSqlConnection.Open(PostgreSqlProvider.ReadSettings(TestDatabase.ConnectionInformation), isReadOnly: true);
}
