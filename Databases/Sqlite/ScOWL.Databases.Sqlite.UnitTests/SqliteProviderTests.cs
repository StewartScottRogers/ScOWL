using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sqlite;

[TestClass]
public sealed class SqliteProviderTests : ProviderContractTests, IDisposable
{
    private readonly TestFile _file = new([
        "CREATE TABLE \"ScOWL Note\" (Id INTEGER, Written TEXT)",
        "INSERT INTO \"ScOWL Note\" VALUES (1, '2026-01-01 00:00:00'), (2, '2026-01-31T14:30:00'), (3, '2026-02-01 00:00:00'), (4, 'soon'), (5, '2026-01-01T02:00:00+02:00'), (6, '2025-12-31 23:59:59.25Z')",
        "CREATE TABLE \"ScOWL Thing\" (Id INTEGER PRIMARY KEY, Name TEXT, Price DECIMAL(9,2), Size REAL, IsOpen BOOLEAN, Day DATE, At DATETIME)",
        """
        INSERT INTO "ScOWL Thing" VALUES
            (1, 'Käse ''n'' "Co"', 1.50, 0.5, 1, '2025-01-02', '2025-01-02 03:04:05'),
            (2, NULL, 20, 2, 0, '2025-02-03', '2025-02-03T00:00:00'),
            (3, printf('%.*c', 10000, 'x'), 300.25, -1, 1, '2025-03-04', '2025-03-04 00:00:00')
        """,
        .. CreateTablesWithKeys(),
        "CREATE TABLE Loose (Id, Data BLOB, Paid MONEY)",
        "INSERT INTO Loose VALUES ('text', x'01FF', 'free'), (7, x'', 5)"]);

    protected override IDatabaseProvider Provider { get; } = new SqliteProvider();

    protected override string ConnectionInformation => _file.Path;

    public void Dispose() => _file.Dispose();

    [TestMethod]
    public void Open_MissingFile_FailsAndCreatesNothing()
    {
        string path = _file.Path + ".missing";

        Assert.ThrowsExactly<DatabaseException>(() => Provider.Open(path));

        Assert.IsFalse(File.Exists(path));
    }

    [TestMethod]
    public void Open_FileOfAnotherKind_Fails()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, new string('x', 5_000));

            Assert.Contains("not a database", Assert.ThrowsExactly<DatabaseException>(() => Provider.Open(path)).Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Open_ReadOnly_SqliteItselfRefusesToWrite()
    {
        using SqliteConnection connection = SqliteConnection.Open(_file.Path, isReadOnly: true);

        Assert.Contains("readonly", Assert.ThrowsExactly<DatabaseException>(() => connection.Query("DELETE FROM Loose", [], CancellationToken.None).ToArray()).Message);
    }

    [TestMethod]
    [DataRow("2026-01-31 23:30:00+02:00", 120)]
    [DataRow("2026-01-31T23:30:00-09:30", -570)]
    [DataRow("2026-01-31T23:30:00Z", 0)]
    [DataRow("2026-01-31 23:30:00", null)]
    public void Convert_Moment_KeepsItsOffsetOnEveryComputer(string stored, int? minutes)
    {
        DateTime written = new(2026, 1, 31, 23, 30, 0);

        object? moment = ColumnKinds.Convert(stored, ColumnKinds.KindOf("TIMESTAMP"));

        if (minutes is null)
        {
            Assert.AreEqual(written, moment);
            Assert.AreEqual(DateTimeKind.Unspecified, ((DateTime)moment!).Kind);
            return;
        }

        // Two of these are equal when they are the same moment, so the offset needs a look of its own.
        Assert.AreEqual((written, TimeSpan.FromMinutes(minutes.Value)), (((DateTimeOffset)moment!).DateTime, ((DateTimeOffset)moment).Offset));
    }

    [TestMethod]
    [DataRow("Person", "Address", "whole")]
    [DataRow("main", "Thing", "plain")]
    public void Run_NameWithADot_TakesTheSchemaOfSqliteFirst(string schema, string name, string expected)
    {
        using TestFile dotted = new(
            "CREATE TABLE \"Person.Address\" (Word TEXT)",
            "INSERT INTO \"Person.Address\" VALUES ('whole')",
            "CREATE TABLE Thing (Word TEXT)",
            "INSERT INTO Thing VALUES ('plain')",
            "CREATE TABLE \"main.Thing\" (Word TEXT)",
            "INSERT INTO \"main.Thing\" VALUES ('whole')");
        SelectBlock block = new([new TableUse(new TableName(schema, name), "t0")], [], [new ColumnSlot(new ColumnReference("t0", "Word"))]);
        using IDatabaseSession session = Provider.Open(dotted.Path);

        object? word = session.Run(new RelationalQuery([block], [new SlotOutput(0)], null, [], false, [], 0, null), CancellationToken.None).Single()[0];

        Assert.AreEqual(expected, word);
    }

    // Address has other types under the same names. None of them may reach the answer.
    [TestMethod]
    public void Run_NameWithADot_HasTheTypesOfThatTable()
    {
        using TestFile dotted = new(
            "CREATE TABLE \"Person.Address\" (Id INTEGER PRIMARY KEY, Active BOOLEAN, Price DECIMAL(10,2), Born DATE)",
            "INSERT INTO \"Person.Address\" VALUES (1, 1, 20, '2000-02-03')",
            "CREATE TABLE Address (Id TEXT, Active TEXT, Price TEXT, Born TEXT)");
        string[] columns = ["Active", "Price", "Born"];
        SelectBlock block = new([new TableUse(new TableName("Person", "Address"), "t0")], [], [.. columns.Select(column => new ColumnSlot(new ColumnReference("t0", column)))]);
        using IDatabaseSession session = Provider.Open(dotted.Path);

        IReadOnlyList<object?> row = session.Run(new RelationalQuery([block], [new SlotOutput(0), new SlotOutput(1), new SlotOutput(2)], null, [], false, [], 0, null), CancellationToken.None).Single();

        CollectionAssert.AreEqual(new object[] { true, 20m, new DateOnly(2000, 2, 3) }, row.ToArray());
    }

    // SQLite keeps "PARENT" as it was written, and no column for a foreign key that names none.
    [TestMethod]
    public void ReadKeys_ForeignKeyWrittenInAnotherWay_HasTheRealNames()
    {
        using TestFile family = new(
            "CREATE TABLE Parent (A INTEGER, B INTEGER, PRIMARY KEY (B, A))",
            "CREATE TABLE Child (X INTEGER, Y INTEGER, Z INTEGER REFERENCES Missing (Id), FOREIGN KEY (x, y) REFERENCES PARENT)");
        using IDatabaseSession session = Provider.Open(family.Path);

        ForeignKey key = session.ReadKeys().ForeignKeys.Single();

        Assert.AreEqual("Parent", key.Parent.Name);
        CollectionAssert.AreEqual(new[] { "X", "Y" }, key.Columns.ToArray());
        CollectionAssert.AreEqual(new[] { "B", "A" }, key.ParentColumns.ToArray());
    }

    [TestMethod]
    public void Run_MomentsWithOffsets_AreComparedAsMoments()
    {
        using TestFile visits = new(
            "CREATE TABLE Visit (Id INTEGER PRIMARY KEY, At TIMESTAMP)",
            "INSERT INTO Visit VALUES (1, '2026-01-31 23:30:00+02:00'), (2, '2026-01-31T21:30:00Z'), (3, '2026-01-31 21:30:00'), (4, '2026-01-31 21:30:00-02:00')");
        TableUse visit = new(new TableName(null, "Visit"), "t0");
        Comparison isSame = new(new ColumnOperand(new ColumnReference("t0", "At")), ComparisonOperator.Equal, new ValueOperand("2026-01-31T21:30:00Z"));
        using IDatabaseSession session = Provider.Open(visits.Path);

        object?[] found = session.Run(
            new RelationalQuery([new SelectBlock([visit], [isSame], [new ColumnSlot(new ColumnReference("t0", "Id"))])], [new SlotOutput(0)], null, [], false, [new OutputOrder(new SlotOutput(0), false)], 0, null),
            CancellationToken.None).Select(row => row[0]).ToArray();

        CollectionAssert.AreEqual(new object[] { 1L, 2L, 3L }, found);
    }

    // Row 4 holds no date-time. Row 5 has the same moment as row 1, in another offset.
    [TestMethod]
    [DataRow("TEXT")]
    [DataRow("VARCHAR(30)")]
    [DataRow("")]
    public void Run_MomentsKeptAsTexts_AreComparedAsMoments(string type)
    {
        const string First = "2026-01-01T00:00:00";
        using TestFile visits = new(
            $"CREATE TABLE Visit (Id INTEGER PRIMARY KEY, At {type})",
            "INSERT INTO Visit VALUES (1, '2026-01-01 00:00:00'), (2, '2026-01-31 14:30:00'), (3, '2026-02-01 00:00:00'), (4, 'soon'), (5, '2026-01-01T02:00:00+02:00')");
        using IDatabaseSession session = Provider.Open(visits.Path);

        CollectionAssert.AreEqual(new object[] { 1L, 2L, 5L }, Find(ComparisonOperator.Less, "2026-02-01T00:00:00"));
        CollectionAssert.AreEqual(new object[] { 1L, 2L, 3L, 5L }, Find(ComparisonOperator.GreaterOrEqual, First));
        CollectionAssert.AreEqual(new object[] { 1L, 5L }, Find(ComparisonOperator.Equal, First));
        CollectionAssert.AreEqual(new object[] { 2L, 3L }, Find(ComparisonOperator.NotEqual, First));

        object?[] Find(ComparisonOperator comparison, string moment)
        {
            Comparison condition = new(new ColumnOperand(new ColumnReference("t0", "At")), comparison, new ValueOperand(moment), AreMoments: true);
            SelectBlock block = new([new TableUse(new TableName(null, "Visit"), "t0")], [condition], [new ColumnSlot(new ColumnReference("t0", "Id"))]);
            RelationalQuery query = new([block], [new SlotOutput(0)], null, [], false, [new OutputOrder(new SlotOutput(0), false)], 0, null);
            return [.. session.Run(query, CancellationToken.None).Select(row => row[0])];
        }
    }

    [TestMethod]
    [DataRow("2026-02-01T00:00:00", 1)]
    [DataRow("2026-02-01T00:00:01", 0)]
    public void Run_LargestMomentKeptAsText_IsComparedAsAMoment(string moment, int groups)
    {
        using TestFile visits = new(
            "CREATE TABLE Visit (Id INTEGER PRIMARY KEY, At TEXT)",
            "INSERT INTO Visit VALUES (1, '2026-01-31 14:30:00'), (2, '2026-02-01 00:00:00')");
        AggregateOutput last = new(AggregateFunction.Maximum, 0, false);
        GroupCondition condition = new(last, ComparisonOperator.GreaterOrEqual, new ValueOperand(moment), AreMoments: true);
        SelectBlock block = new([new TableUse(new TableName(null, "Visit"), "t0")], [], [new ColumnSlot(new ColumnReference("t0", "At"))]);
        using IDatabaseSession session = Provider.Open(visits.Path);

        Assert.HasCount(groups, session.Run(new RelationalQuery([block], [last], [], [condition], false, [], 0, null), CancellationToken.None).ToArray());
    }

    [TestMethod]
    public void Run_ValuesThatDoNotFitTheirColumn_StayAsTheyAre()
    {
        TableUse loose = new(new TableName(null, "Loose"), "t0");
        Slot[] slots = [.. new[] { "Id", "Data", "Paid" }.Select(column => new ColumnSlot(new ColumnReference("t0", column)))];
        using IDatabaseSession session = Provider.Open(_file.Path);

        IReadOnlyList<object?>[] rows = session.Run(
            new RelationalQuery([new SelectBlock([loose], [], slots)], [new SlotOutput(0), new SlotOutput(1), new SlotOutput(2)], null, [], false, [new OutputOrder(new SlotOutput(0), false)], 0, null),
            CancellationToken.None).ToArray();

        Assert.AreEqual((7L, 5m), (rows[0][0], rows[0][2]));
        Assert.AreEqual(("text", "free"), (rows[1][0], rows[1][2]));
        CollectionAssert.AreEqual(new byte[] { 1, 255 }, (byte[])rows[1][1]!);
        Assert.IsEmpty((byte[])rows[0][1]!);
    }
}
