using ScOWL.Command.Abstractions;
using ScOWL.Commands;
using ScOWL.Databases.Abstractions;
using ScOWL.Formats.Turtle;

namespace ScOWL.Databases.MySql;

/// <summary>What MySQL and MariaDB both do.</summary>
public abstract class ServerContractTests : ProviderContractTests
{
    protected sealed override string ConnectionInformation => Database.ConnectionInformation;

    protected sealed override bool ConvertsTextsToDecimals => false;

    private protected abstract TestDatabase Database { get; }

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

    [TestMethod]
    public void Check_TableOfAnotherDatabase_FindsItsColumns()
    {
        (int exitCode, string output) = RunOnMapping(Check(), Map($"{Database.OtherName}.Elsewhere", "Code"), Map("\"ScOWL Thing\"", "Name"));

        Assert.AreEqual(ScOWLExitCodes.Success, exitCode, output);
        Assert.Contains("4 of 4 linked columns are in the database.", output);
    }

    // The unqualified names are those of the connection's own database, although another one is read as well.
    [TestMethod]
    public void Check_NameWithoutADatabase_IsNotFoundInAnotherDatabase()
    {
        (int exitCode, string output) = RunOnMapping(
            Check(), Map($"{Database.OtherName}.Elsewhere", "Code"), Map("Elsewhere", "Code"), Map("\"ScOWL Thing\"", "Extra"));

        Assert.AreEqual(ScOWLExitCodes.Failure, exitCode, output);
        Assert.Contains("Missing: Elsewhere, column Code", output);
        Assert.Contains("Missing: ScOWL Thing, column Extra", output);
        Assert.Contains("3 of 6 linked columns are in the database.", output);
    }

    [TestMethod]
    public void Coverage_ListsTheDatabasesThatTheMappingNamesAndNoOthers()
    {
        (int exitCode, string output) = RunOnMapping(
            new CoverageCommand([new TurtleReader()], new DiskFileSource(), [Provider], _ => null), Map($"{Database.OtherName}.Elsewhere", "Code"));

        Assert.AreEqual(ScOWLExitCodes.Success, exitCode, output);
        Assert.Contains($"Not linked in {Database.OtherName}.Elsewhere: IsSet", output);
        Assert.Contains($"Table not linked: {Database.OtherName}.ScOWL Thing (2 columns)", output);
        Assert.Contains(".Link (4 columns)", output);
        Assert.DoesNotContain("_random.", output);
    }

    [TestMethod]
    public void Draft_ReadsOnlyTheDatabaseOfTheConnection()
    {
        using StringWriter output = new();
        using StringWriter error = new();

        int exitCode = new DraftCommand([Provider], _ => null).Run(new ScOWLInvocation(
            ["--database", Provider.Name, "--connection", ConnectionInformation], TextReader.Null, output, error, CancellationToken.None));

        Assert.AreEqual(ScOWLExitCodes.Success, exitCode, error.ToString());
        Assert.DoesNotContain("Elsewhere", output.ToString() + error);
    }

    // The server takes "A" and "a" for the same text, and '7b' for the number 7, unless the query knows that the column is a text.
    [TestMethod]
    [DataRow("A", true, 1)]
    [DataRow("a", true, 0)]
    [DataRow(7L, false, 0)]
    public void Run_TableOfAnotherDatabase_IsComparedByTheTypesOfItsColumns(object value, bool isKey, int expected)
    {
        TableUse elsewhere = new(new TableName(Database.OtherName, "Elsewhere"), "t1");
        Comparison same = new(new ColumnOperand(new ColumnReference("t1", "Code")), ComparisonOperator.Equal, new ValueOperand(value), AreKeys: isKey);
        SelectBlock direct = new([elsewhere], [same], [new ColumnSlot(new ColumnReference("t1", "IsSet"))]);
        SelectBlock inside = new(
            [new TableUse(new TableName(null, "Link"), "t0")], [new NoneExist([elsewhere], [same])], [new ColumnSlot(new ColumnReference("t0", "Whole"))]);
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        // One session, and first a question that names no other database.
        _ = session.Explain(new RelationalQuery([inside with { Conditions = [] }], [new SlotOutput(0)], null, [], false, [], 0, null));

        Assert.AreEqual(expected == 0 ? 2 : 0, Answer(inside).Length);
        object?[] found = Answer(direct);
        Assert.HasCount(expected, found);
        Assert.IsTrue(found.All(truth => truth is true));

        object?[] Answer(SelectBlock block) =>
            [.. session.Run(new RelationalQuery([block], [new SlotOutput(0)], null, [], false, [], 0, null), CancellationToken.None).Select(row => row[0])];
    }

    [TestMethod]
    public void ReadColumns_WithoutNames_ReadsOnlyTheDatabaseOfTheConnection()
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        Assert.DoesNotContain(column => column.Table.Schema == Database.OtherName, session.ReadColumns());
    }

    // A name that a mapping writes goes to the server as a value, whatever is in it.
    [TestMethod]
    public void ReadColumns_NameThatLooksLikeSql_IsOnlyAName()
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        IReadOnlyList<DatabaseColumn> columns = session.ReadColumns([new TableName("x') OR ('1' = '1", "Link")]);

        CollectionAssert.AreEquivalent(session.ReadColumns().ToArray(), columns.ToArray());
    }

    [TestMethod]
    public void Open_ReadOnly_TheServerItselfRefusesToWrite()
    {
        using MySqlConnection connection = Database.Open();

        foreach (string change in new[] { "DELETE FROM Link", "CREATE TABLE Other (Id int)" })
        {
            Assert.Contains("READ ONLY", Assert.ThrowsExactly<DatabaseException>(() => Run(connection, change)).Message);
        }

        Assert.AreEqual(2L, One(connection, "SELECT COUNT(*) FROM Link"));
    }

    [TestMethod]
    public void Query_SeveralStatementsAtOnce_AreRefused()
    {
        using MySqlConnection connection = Database.Open();

        Assert.Contains("syntax", Assert.ThrowsExactly<DatabaseException>(() => Run(connection, "SELECT 1; SELECT 2")).Message);
    }

    [TestMethod]
    public void Query_MoreRowsThanArriveAtOnce_AllArriveInOrder()
    {
        using MySqlConnection connection = Database.Open();

        long[] numbers = connection.Query("WITH RECURSIVE s AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM s WHERE n < 1000) SELECT n FROM s ORDER BY n", [], CancellationToken.None)
            .Select(row => (long)row[0]!).ToArray();

        Assert.IsTrue(numbers.SequenceEqual(Enumerable.Range(1, 1000).Select(number => (long)number)));
    }

    [TestMethod]
    public void Query_StoppedEarlyOrFailed_LeavesTheConnectionUsable()
    {
        using MySqlConnection connection = Database.Open();

        Assert.AreEqual(1L, connection.Query("WITH RECURSIVE s AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM s WHERE n < 1000) SELECT n FROM s ORDER BY n", [], CancellationToken.None).First()[0]);
        Assert.ThrowsExactly<DatabaseException>(() => Run(connection, "SELECT Nothing FROM Link"));
        Assert.ThrowsExactly<DatabaseException>(() => Run(connection, "SELECT (SELECT Whole FROM Link) FROM Link"));

        Assert.AreEqual(1L, One(connection, "SELECT 1"));
    }

    [TestMethod]
    public void Query_SecondQuestionBeforeTheFirstIsRead_IsRefused()
    {
        using MySqlConnection connection = Database.Open();

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            connection.Query("SELECT 1", [], CancellationToken.None).SelectMany(_ => connection.Query("SELECT 2", [], CancellationToken.None)).ToArray());
    }

    [TestMethod]
    public void Query_EveryOtherType_HasItsOwnValue()
    {
        using MySqlConnection connection = Database.Open(isReadOnly: false);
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
    [DataRow("Moment", "2025-01-02T05:34:05.25+02:30", 1)]
    [DataRow("Moment", "2025-01-01T22:04:05.25-05:00", 1)]
    [DataRow("Moment", "2025-01-02T03:04:05.25+02:00", 0)]
    public void Run_TextFromAnIri_FindsOnlyWhatIsWrittenThatWay(string column, string text, int expected) =>
        Assert.AreEqual(expected, CountLinks(new ColumnOperand(new ColumnReference("t0", column)), new ValueOperand(text)));

    [TestMethod]
    public void Run_NumberBesideAText_IsNotReadFromItsStart()
    {
        ColumnOperand words = new(new ColumnReference("t0", "Words"));

        Assert.AreEqual(0, CountLinks(words, new ValueOperand(7L)));
        Assert.AreEqual(0, CountLinks(words, new ColumnOperand(new ColumnReference("t0", "Whole"))));
    }

    private CheckCommand Check() => new([new TurtleReader()], new DiskFileSource(), [Provider], _ => null);

    // A map of one table, whose rows are named by Id and have one property.
    private static string Map(string table, string column) => $$"""
        [ rr:logicalTable [ rr:tableName "{{table.Replace("\"", "\\\"", StringComparison.Ordinal)}}" ] ;
          rr:subjectMap [ rr:template "http://example.com/{{Guid.NewGuid():N}}/{Id}" ] ;
          rr:predicateObjectMap [ rr:predicate <http://example.com/p> ; rr:objectMap [ rr:column "{{column}}" ] ] ] .
        """;

    private (int ExitCode, string Output) RunOnMapping(IScOWLCommand command, params string[] maps)
    {
        string file = Path.Combine(Path.GetTempPath(), $"scowl-{Guid.NewGuid():N}.ttl");
        File.WriteAllText(file, "@prefix rr: <http://www.w3.org/ns/r2rml#> .\n" + string.Join('\n', maps));
        try
        {
            using StringWriter output = new();
            using StringWriter error = new();
            int exitCode = command.Run(new ScOWLInvocation(
                ["--ontology", file, "--database", Provider.Name, "--connection", ConnectionInformation], TextReader.Null, output, error, CancellationToken.None));
            return (exitCode, output.ToString() + error);
        }
        finally
        {
            File.Delete(file);
        }
    }

    private int CountLinks(Operand left, Operand right)
    {
        SelectBlock block = new([new TableUse(new TableName(null, "Link"), "t0")], [new Comparison(left, ComparisonOperator.Equal, right)], [new ColumnSlot(new ColumnReference("t0", "Whole"))]);
        using IDatabaseSession session = Provider.Open(ConnectionInformation);
        return session.Run(new RelationalQuery([block], [new SlotOutput(0)], null, [], false, [], 0, null), CancellationToken.None).Count();
    }

    private static object? One(MySqlConnection connection, string sql) => connection.Query(sql, [], CancellationToken.None).Single()[0];

    private protected static void Run(MySqlConnection connection, string sql) => _ = connection.Query(sql, [], CancellationToken.None).Count();
}
