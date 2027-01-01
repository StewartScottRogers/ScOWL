using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Odbc;

namespace ScOWL.Databases.Oracle;

[TestClass]
public sealed class OracleProviderTests : ProviderContractTests
{
    protected override bool ConvertsTexts => false;

    protected override IDatabaseProvider Provider { get; } = new OracleProvider();

    protected override string ConnectionInformation => TestDatabase.ConnectionInformation;

    [TestMethod]
    public void Open_WrongPassword_FailsWithoutRepeatingIt()
    {
        // The last of two equal settings counts.
        DatabaseException exception = Assert.ThrowsExactly<DatabaseException>(() => Provider.Open($"{ConnectionInformation};Password=hunter2"));

        Assert.Contains("ORA-01017", exception.Message);
        Assert.DoesNotContain("hunter2", exception.Message);
    }

    [TestMethod]
    public void Open_ReadOnly_OracleItselfRefusesToChangeRows()
    {
        using OdbcConnection connection = OracleProvider.Connect(ConnectionInformation, isReadOnly: true);

        foreach (string change in new[] { "DELETE FROM Link", "INSERT INTO Space VALUES (3, 'c', 'c')", "UPDATE Space SET Word = 'c'" })
        {
            Assert.Contains("READ ONLY", Assert.ThrowsExactly<DatabaseException>(() => connection.Execute(change)).Message);
        }

        Assert.AreEqual(2m, connection.Query("SELECT COUNT(*) FROM Link", [], CancellationToken.None).Single()[0]);
    }

    // To Oracle itself, a CLOB cannot be compared at all.
    [TestMethod]
    [DataRow("LINK", "STORY", 1)]
    [DataRow("SPACE", "WORD", 2)]
    [DataRow("SPACE", "LETTERS", 2)]
    public void Run_DifferentTexts_AreToldByEveryLetter(string table, string column, int expected)
    {
        RelationalQuery query = Select(table, column) with { IsDistinct = true };

        Assert.HasCount(expected, Run(query));
    }

    [TestMethod]
    public void Run_TextFilledUpWithSpaces_IsReadAndFoundWithoutThem()
    {
        Assert.AreEqual("a", Run(Select("Space", "Letters", Compare("Letters", "a"))).Single()[0]);
    }

    // Oracle stores an empty VARCHAR2 as NULL, so ScOWL finds no value there. An empty CLOB stays an empty text.
    [TestMethod]
    public void Run_EmptyText_IsMissingInAVarchar2AndEmptyInAClob()
    {
        Assert.IsNull(Run(Select("Blank", "Word", Compare("Id", 1L))).Single()[0]);
        Assert.IsEmpty(Run(Select("Blank", "Id", new HasValue(new ColumnReference("t0", "Word")), Compare("Id", 1L))));
        Assert.IsEmpty(Run(Select("Blank", "Id", Compare("Word", ""))));

        Assert.AreEqual("", Run(Select("Blank", "Story", Compare("Id", 1L))).Single()[0]);
        Assert.AreEqual(1L, Run(Select("Blank", "Id", Compare("Story", ""))).Single()[0]);
    }

    // Oracle's driver has several ways to cut such a text short: it counts emoji wrong, and takes it apart into pieces.
    [TestMethod]
    [DataRow(1)]
    [DataRow(1_169)]
    [DataRow(1_170)]
    [DataRow(1_171)]
    [DataRow(4_600)]
    public void Run_TextWithEmoji_GoesThereAndBackWhole(int times)
    {
        string text = string.Concat(Enumerable.Repeat("aä😀", times));
        RelationalQuery query = Select("Blank", "Id", Compare("Id", 1L));
        SelectBlock block = query.Blocks[0] with { Slots = [new TextSlot(new JoinedTextOperand([.. text.Chunk(4_000).Select(part => new ValueOperand(new string(part)))]))] };

        Assert.AreEqual(text, Run(query with { Blocks = [block] }).Single()[0]);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(500)]
    public void Query_ShortTextWithEmoji_ArrivesWhole(int times)
    {
        using OdbcConnection connection = OracleProvider.Connect(ConnectionInformation, isReadOnly: true);

        object? text = connection.Query("SELECT SUBSTR(RPAD('aä😀', 4000, 'aä😀'), 1, 3 * ?) FROM DUAL", [(decimal)times], CancellationToken.None).Single()[0];

        Assert.AreEqual(string.Concat(Enumerable.Repeat("aä😀", times)), text);
    }

    [TestMethod]
    public void Run_StatementThatTheDriverWouldCut_IsRefused()
    {
        Condition[] conditions = [.. Enumerable.Repeat(Compare("Id", 1L), 3_000)];

        Assert.Contains("too large", Assert.ThrowsExactly<DatabaseException>(() => Run(Select("Blank", "Id", conditions))).Message);
    }

    [TestMethod]
    public void Run_DateWithATime_KeepsTheTime()
    {
        object?[] days = [.. Run(Select("Link", "Day")).Select(row => row[0])];

        CollectionAssert.AreEquivalent(new object[] { new DateOnly(2025, 1, 2), new DateTime(2025, 1, 2, 3, 4, 5) }, days);
    }

    [TestMethod]
    public void Run_TimeWithAnOffset_IsInUtc()
    {
        DateTime moment = (DateTime)Run(Select("Link", "Exact", Compare("Whole", 0L))).Single()[0]!;

        Assert.AreEqual(new DateTime(2025, 1, 2, 3, 4, 5, 250, DateTimeKind.Utc), moment);
        Assert.AreEqual(DateTimeKind.Utc, moment.Kind);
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
        Assert.HasCount(expected, Run(Select("Link", "Whole", Compare(column, text))));

    [TestMethod]
    public void Run_NumberBesideAText_IsNoError()
    {
        ColumnOperand words = new(new ColumnReference("t0", "Words"));

        Assert.IsEmpty(Run(Select("Link", "Whole", Compare("Words", 7L))));
        Assert.IsEmpty(Run(Select("Link", "Whole", new Comparison(words, ComparisonOperator.Equal, new ColumnOperand(new ColumnReference("t0", "Whole"))))));
    }

    private static Comparison Compare(string column, object value) =>
        new(new ColumnOperand(new ColumnReference("t0", column)), ComparisonOperator.Equal, new ValueOperand(value));

    private static RelationalQuery Select(string table, string column, params Condition[] conditions)
    {
        SelectBlock block = new([new TableUse(new TableName(null, table), "t0")], conditions, [new ColumnSlot(new ColumnReference("t0", column))]);
        return new RelationalQuery([block], [new SlotOutput(0)], null, [], false, [], 0, null);
    }

    private IReadOnlyList<object?>[] Run(RelationalQuery query)
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);
        return session.Run(query, CancellationToken.None).ToArray();
    }
}
