using System.Diagnostics;
using System.Globalization;
using ScOWL.Databases.Abstractions;
using ScOWL.Mapping;
using ScOWL.Ontology;
using ScOWL.Query;
using ScOWL.Rdf;

namespace ScOWL.Databases;

/// <summary>
/// What every provider must do. A provider's integration tests link this file and add a class that derives from it.
/// The derived class creates the table <c>ScOWL Thing</c> in its own SQL, with these columns and rows:
/// <code>
/// Id (whole number)  Name (unicode text, can be NULL)  Price (decimal(9,2))  Size (double)  IsOpen (boolean)  Day (date)    At (date and time)
/// 1                  Käse 'n' "Co"                     1.50                  0.5            true              2025-01-02    2025-01-02 03:04:05
/// 2                  NULL                              20.00                 2              false             2025-02-03    2025-02-03 00:00:00
/// 3                  the letter x, 10 000 times        300.25                -1             true              2025-03-04    2025-03-04 00:00:00
/// </code>
/// It also creates the table <c>ScOWL Note</c>, which keeps date-times as texts:
/// <code>
/// Id (whole number)  Written (text of at most 40 characters)
/// 1                  2026-01-01 00:00:00
/// 2                  2026-01-31T14:30:00
/// 3                  2026-02-01 00:00:00
/// 4                  soon
/// 5                  2026-01-01T02:00:00+02:00
/// 6                  2025-12-31 23:59:59.25Z
/// </code>
/// </summary>
public abstract class ProviderContractTests
{
    private const string TableNameText = "ScOWL Thing";

    // Written is a column of texts, and one of them is the word soon. As texts, 100 comes before 60.
    private const string NumbersKeptAsTexts = """
        ex:Notes rr:logicalTable [ rr:tableName "\"ScOWL Note\"" ] ; rr:subjectMap [ rr:template "http://example.com/note/{Id}" ; rr:class ex:Note ] ;
            rr:predicateObjectMap [ rr:predicate ex:number ; rr:objectMap [ rr:column "Id" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate ex:written ; rr:objectMap [ rr:column "Written" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate ex:ranged ; rr:objectMap [ rr:column "Written" ] ] .
        ex:ranged a owl:DatatypeProperty ; rdfs:range xsd:decimal .
        """;

    // The same rows again, as things with numbers and texts for the functions to work on.
    private const string Things = """
        ex:Things rr:logicalTable [ rr:tableName "\"ScOWL Thing\"" ] ; rr:subjectMap [ rr:template "http://example.com/thing/{Id}" ; rr:class ex:Thing ] ;
            rr:predicateObjectMap [ rr:predicate ex:id ; rr:objectMap [ rr:column "Id" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate ex:price ; rr:objectMap [ rr:column "Price" ; rr:datatype xsd:decimal ] ] ,
                [ rr:predicate ex:size ; rr:objectMap [ rr:column "Size" ; rr:datatype xsd:double ] ] ,
                [ rr:predicate ex:name ; rr:objectMap [ rr:column "Name" ; rr:datatype xsd:string ] ] ,
                [ rr:predicate ex:priceAsWhole ; rr:objectMap [ rr:column "Price" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate ex:sizeAsWhole ; rr:objectMap [ rr:column "Size" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate ex:priceAsText ; rr:objectMap [ rr:column "Price" ; rr:datatype xsd:string ] ] ,
                [ rr:predicate ex:wrongFlag ; rr:objectMap [ rr:column "Id" ; rr:datatype xsd:boolean ] ] ,
                [ rr:predicate ex:wrongMoment ; rr:objectMap [ rr:column "Id" ; rr:datatype xsd:dateTime ] ] ,
                [ rr:predicate ex:wrongNumber ; rr:objectMap [ rr:column "Name" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate ex:anyName ; rr:objectMap [ rr:column "Name" ] ] ,
                [ rr:predicate ex:anyPrice ; rr:objectMap [ rr:column "Price" ] ] ,
                [ rr:predicate ex:anyOpen ; rr:objectMap [ rr:column "IsOpen" ] ] ,
                [ rr:predicate ex:anyAt ; rr:objectMap [ rr:column "At" ] ] .
        ex:Texts rr:logicalTable [ rr:tableName "\"ScOWL Note\"" ] ; rr:subjectMap [ rr:template "http://example.com/note/{Id}" ; rr:class ex:Text ] ;
            rr:predicateObjectMap [ rr:predicate ex:textId ; rr:objectMap [ rr:column "Id" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate ex:text ; rr:objectMap [ rr:column "Written" ; rr:datatype xsd:string ] ] .
        """;

    /// <summary>Gets whether the database reads numbers from texts. One that does not must refuse such a question.</summary>
    protected virtual bool ConvertsTexts => true;

    /// <summary>Whether it can also make a number with digits after the point of one.</summary>
    protected virtual bool ConvertsTextsToDecimals => ConvertsTexts;

    /// <summary>Gets the provider.</summary>
    protected abstract IDatabaseProvider Provider { get; }

    /// <summary>Gets what it needs to connect to the test database.</summary>
    protected abstract string ConnectionInformation { get; }

    /// <summary>Writes the statements that create the tables with keys, and one with a dot in its name, which every test database needs.</summary>
    /// <param name="open">What stands before a name.</param>
    /// <param name="close">What stands after a name.</param>
    /// <returns>The statements, in the order to run them. "ScOWL Thing" must be there already.</returns>
    internal static string[] CreateTablesWithKeys(char open = '"', char close = '"')
    {
        const string Place = "CREATE TABLE \"ScOWL Place\" (\"Area\" int NOT NULL, \"Number\" int NOT NULL, PRIMARY KEY (\"Number\", \"Area\"))";
        const string Visit = """
            CREATE TABLE "ScOWL Visit" ("Code" int NOT NULL PRIMARY KEY, "Thing" int, "PlaceArea" int, "PlaceNumber" int,
                FOREIGN KEY ("Thing") REFERENCES "ScOWL Thing" ("Id"), FOREIGN KEY ("PlaceNumber", "PlaceArea") REFERENCES "ScOWL Place" ("Number", "Area"))
            """;
        const string Dotted = "CREATE TABLE \"ScOWL.Dotted\" (\"Id\" int NOT NULL)";
        const string Row = "INSERT INTO \"ScOWL.Dotted\" VALUES (7)";
        return [.. new[] { Place, Visit, Dotted, Row }.Select(Quote)];

        string Quote(string sql) => string.Concat(sql.Split('"').Select((part, index) => index % 2 == 0 ? part : $"{open}{part}{close}"));
    }

    // Asks first, outside every assertion, so that a computer without the database skips the test instead of failing it.
    [TestInitialize]
    public void SkipWithoutADatabase() => _ = ConnectionInformation;

    [TestMethod]
    public void ReadColumns_FindsTheTable()
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        string[] columns = session.ReadColumns()
            .Where(column => column.Table.Name == TableNameText)
            .Select(column => column.Name)
            .ToArray();

        CollectionAssert.AreEquivalent(new[] { "Id", "Name", "Price", "Size", "IsOpen", "Day", "At" }, columns);
    }

    [TestMethod]
    public void ReadKeys_FindsKeysOfOneAndOfTwoColumns()
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        DatabaseKeys keys = session.ReadKeys();

        string[] primary = [.. keys.PrimaryKeys.Where(key => key.Table.Name.StartsWith("ScOWL", StringComparison.Ordinal)).Select(key => $"{key.Table.Name}: {string.Join(", ", key.Columns)}")];
        CollectionAssert.AreEquivalent(new[] { "ScOWL Place: Number, Area", "ScOWL Thing: Id", "ScOWL Visit: Code" }, primary);
        string[] foreign = [.. keys.ForeignKeys
            .Where(key => key.Table.Name == "ScOWL Visit")
            .Select(key => $"{string.Join(", ", key.Columns)} -> {key.Parent.Name}: {string.Join(", ", key.ParentColumns)}")];
        CollectionAssert.AreEquivalent(new[] { "Thing -> ScOWL Thing: Id", "PlaceNumber, PlaceArea -> ScOWL Place: Number, Area" }, foreign);
        IReadOnlyList<DatabaseColumn> columns = session.ReadColumns();
        Assert.IsTrue(keys.PrimaryKeys.All(key => columns.Any(column => column.Table == key.Table)));
        Assert.IsTrue(keys.ForeignKeys.All(key => columns.Any(column => column.Table == key.Parent)));
    }

    // The ontology files say ScOWL.Dotted, which reads as a table Dotted in a schema ScOWL. There is neither.
    [TestMethod]
    public void Run_NameWithADotWithoutSuchASchema_IsTheTableOfThatWholeName()
    {
        SelectBlock block = new([new TableUse(new TableName("ScOWL", "Dotted"), "t0")], [], [new ColumnSlot(new ColumnReference("t0", "Id"))]);
        RelationalQuery query = new([block], [new SlotOutput(0)], null, [], false, [], 0, null);

        Assert.AreEqual(7L, Convert.ToInt64(Run(query).Single()[0], CultureInfo.InvariantCulture));
    }

    /// <summary>Reads the column word of the table that Person.Address means, where a schema and a whole name are both there.</summary>
    protected string ReadPersonAddress()
    {
        SelectBlock block = new([new TableUse(new TableName("Person", "Address"), "t0")], [], [new ColumnSlot(new ColumnReference("t0", "Word"))]);
        RelationalQuery query = new([block], [new SlotOutput(0)], null, [], false, [], 0, null);
        return (string)Run(query).Single()[0]!;
    }

    [TestMethod]
    public void Run_EveryType_BecomesTheAgreedDotNetType()
    {
        IReadOnlyList<object?> row = Run(Select(["Id", "Name", "Price", "Size", "IsOpen", "Day", "At"], IdIs(1))).Single();

        object[] expected = [1L, "Käse 'n' \"Co\"", 1.50m, 0.5, true, new DateOnly(2025, 1, 2), new DateTime(2025, 1, 2, 3, 4, 5)];
        CollectionAssert.AreEqual(expected, row.ToArray());
    }

    [TestMethod]
    public void Run_Null_IsNull()
    {
        Assert.IsNull(Run(Select(["Name"], IdIs(2))).Single()[0]);
    }

    [TestMethod]
    public void Run_LongText_ArrivesWhole()
    {
        Assert.AreEqual(new string('x', 10_000), Run(Select(["Name"], IdIs(3))).Single()[0]);
    }

    [TestMethod]
    public void Run_ValueOfEveryType_IsComparedAsThatType()
    {
        AssertFinds(1, "Name", "Käse 'n' \"Co\"");
        AssertFinds(2, "Price", 20m);
        AssertFinds(3, "Size", -1.0);
        AssertFinds(2, "IsOpen", false);
    }

    [TestMethod]
    public void Run_TextThatLooksLikeSql_IsOnlyAText()
    {
        Assert.IsEmpty(Run(Select(["Id"], Compare("Name", "' OR 1=1 --"))));
    }

    [TestMethod]
    public void Run_OrderOffsetAndLimit_PickTheRightRows()
    {
        RelationalQuery all = Select(["Id"]) with { Order = [new OutputOrder(new SlotOutput(0), IsDescending: true)] };

        CollectionAssert.AreEqual(new object[] { 3L, 2L, 1L }, Ids(all));
        CollectionAssert.AreEqual(new object[] { 2L }, Ids(all with { Offset = 1, Limit = 1 }));
        CollectionAssert.AreEqual(new object[] { 1L }, Ids(all with { Offset = 2 }));
        Assert.IsEmpty(Ids(all with { Limit = 0 }));
    }

    [TestMethod]
    public void Run_ThreeBlocksWithSlotsOfDifferentTypes_KeepTheTypesApart()
    {
        TableName table = FindTable();
        ColumnReference price = new("t0", "Price");
        Slot[] slots = [new EmptySlot(table, "Name"), new EmptySlot(table, "Day"), new EmptySlot(table, "Price")];
        SelectBlock empty = new([new TableUse(table, "t0")], [IdIs(1)], slots);

        IReadOnlyList<object?>[] rows = Run(new RelationalQuery(
            [
                empty with { Slots = [new ColumnSlot(new ColumnReference("t0", "Name")), slots[1], slots[2]] },
                empty with { Slots = [slots[0], new ColumnSlot(new ColumnReference("t0", "Day")), slots[2]] },
                empty with { Slots = [slots[0], slots[1], new ColumnSlot(price)] },
            ],
            [new SlotOutput(0), new SlotOutput(1), new SlotOutput(2)],
            null,
            [],
            false,
            [],
            0,
            null));

        CollectionAssert.AreEquivalent(new object[] { "Käse 'n' \"Co\"", new DateOnly(2025, 1, 2), 1.50m }, rows.Select(row => row.Single(value => value is not null)).ToArray());
    }

    [TestMethod]
    public void Run_CalculationsOverWholeNumbers_KeepFractionsAndStayWhole()
    {
        AggregateFunction[] functions = [AggregateFunction.Count, AggregateFunction.Sum, AggregateFunction.Minimum, AggregateFunction.Maximum];
        RelationalQuery query = Select(["Id"], new Comparison(new ColumnOperand(new ColumnReference("t0", "Id")), ComparisonOperator.Less, new ValueOperand(3L))) with
        {
            Projection = [new RowCountOutput(), .. functions.Select(function => new AggregateOutput(function, 0, IsDistinct: false))],
            Grouping = [],
        };

        CollectionAssert.AreEqual(new object[] { 2L, 2L, 3L, 1L, 2L }, Run(query).Single().ToArray());
        RelationalQuery average = query with { Projection = [new AggregateOutput(AggregateFunction.Average, 0, IsDistinct: false)] };
        Assert.AreEqual(1.5m, Run(average).Single()[0]);
    }

    [TestMethod]
    public void Run_CalculationsOverFractions_KeepTheirType()
    {
        RelationalQuery query = Select(["Price", "Size"]) with
        {
            Projection = [new AggregateOutput(AggregateFunction.Sum, 0, IsDistinct: false), new AggregateOutput(AggregateFunction.Average, 1, IsDistinct: false)],
            Grouping = [],
        };

        CollectionAssert.AreEqual(new object[] { 321.75m, 0.5 }, Run(query).Single().ToArray());
    }

    [TestMethod]
    public void Run_Groups_AreCountedAndSorted()
    {
        RelationalQuery query = Select(["IsOpen", "Id"]) with
        {
            Projection = [new SlotOutput(0), new RowCountOutput()],
            Grouping = [0],
            Order = [new OutputOrder(new RowCountOutput(), IsDescending: true)],
        };

        IReadOnlyList<object?>[] rows = Run(query);

        CollectionAssert.AreEqual(new object[] { true, 2L }, rows[0].ToArray());
        CollectionAssert.AreEqual(new object[] { false, 1L }, rows[1].ToArray());
        Assert.AreEqual(2L, Run(Select(["IsOpen", "Id"]) with { Projection = [new AggregateOutput(AggregateFunction.Count, 0, IsDistinct: true)], Grouping = [] }).Single()[0]);
    }

    [TestMethod]
    public void Run_CalculationOverNoRows_IsOneRow()
    {
        RelationalQuery query = Select(["Id"], IdIs(99)) with
        {
            Projection = [new RowCountOutput(), new AggregateOutput(AggregateFunction.Sum, 0, IsDistinct: false)],
            Grouping = [],
        };

        CollectionAssert.AreEqual(new object?[] { 0L, null }, Run(query).Single().ToArray());
    }

    [TestMethod]
    public void Run_GroupConditions_LeaveGroupsOut()
    {
        RelationalQuery query = Select(["IsOpen", "Id", "At"]) with { Projection = [new SlotOutput(0)], Grouping = [0] };

        IReadOnlyList<object?>[] large = Run(query with { GroupConditions = [new GroupCondition(new RowCountOutput(), ComparisonOperator.Greater, new ValueOperand(1L))] });
        IReadOnlyList<object?>[] early = Run(query with
        {
            GroupConditions = [new GroupCondition(new AggregateOutput(AggregateFunction.Maximum, 2, IsDistinct: false), ComparisonOperator.LessOrEqual, new ValueOperand("2025-02-03T00:00:00"))],
        });

        Assert.IsTrue((bool)large.Single()[0]!);
        Assert.IsFalse((bool)early.Single()[0]!);
    }

    [TestMethod]
    public void Run_NoneExist_FindsTheRowsWithoutAPartner()
    {
        TableUse other = new(FindTable(), "t1");
        Comparison isLater = new(new ColumnOperand(new ColumnReference("t1", "Id")), ComparisonOperator.Greater, new ColumnOperand(new ColumnReference("t0", "Id")));

        CollectionAssert.AreEqual(new object[] { 3L }, Ids(Select(["Id"], new NoneExist([other], [isLater]))));
    }

    [TestMethod]
    public void Run_SameRowInTwoBlocks_IsKeptApartOnlyByAConstant()
    {
        RelationalQuery one = Select(["Id"], IdIs(1));
        SelectBlock block = one.Blocks[0];
        SelectBlock[] numbered = [.. Enumerable.Range(0, 2).Select(number => block with { Slots = [.. block.Slots, new ConstantSlot(number)] })];

        Assert.HasCount(1, Run(one with { Blocks = [block, block] }));
        Assert.HasCount(2, Run(one with { Blocks = numbered }));
    }

    [TestMethod]
    public void Run_Order_PutsNullFirst()
    {
        RelationalQuery query = Select(["Name", "Id"]) with { Projection = [new SlotOutput(1)], Order = [new OutputOrder(new SlotOutput(0), IsDescending: false)] };

        Assert.AreEqual(2L, Ids(query)[0]);
    }

    [TestMethod]
    public void Run_DateAndTimeFromAQuestion_FindsTheRow()
    {
        AssertFinds(1, "At", "2025-01-02T03:04:05");
        AssertFinds(2, "At", "2025-02-03T00:00:00");
        AssertFinds(3, "Day", "2025-03-04");
    }

    [TestMethod]
    public void Explain_Query_IsASelectWithItsValuesBesideIt()
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        DatabaseStatement statement = session.Explain(SelectNotes("Id", new Comparison(new ColumnOperand(new ColumnReference("t0", "Written")), ComparisonOperator.Equal, new ValueOperand("soon"))));

        Assert.StartsWith("SELECT", statement.Text);
        Assert.Contains("ScOWL Note", statement.Text);
        Assert.DoesNotContain("soon", statement.Text);
        CollectionAssert.Contains(statement.Values.ToArray(), "soon");
    }

    // Each of these is another IRI, although a database may take it for the same number or text.
    [TestMethod]
    [DataRow("Id", "1", "1")]
    [DataRow("Id", "01", "")]
    [DataRow("Id", "1.0", "")]
    [DataRow("Id", "1e0", "")]
    [DataRow("Id", "+1", "")]
    [DataRow("Id", "1 ", "")]
    [DataRow("Id", " 1", "")]
    [DataRow("Id", "", "")]
    [DataRow("Id", "abc", "")]
    [DataRow("Id", "99999999999999999999", "")]
    [DataRow("Written", "soon", "4")]
    [DataRow("Written", "SOON", "")]
    [DataRow("Written", "soon ", "")]
    [DataRow("Written", "soo", "")]
    [DataRow("Written", "", "")]
    public void Run_KeyFromAnIri_IsOnlyTheKeyThatIsWrittenSo(string column, string key, string expected)
    {
        ColumnOperand compared = new(new ColumnReference("t0", column));
        string others = string.Join(' ', Enumerable.Range(1, 6).Where(id => id.ToString(CultureInfo.InvariantCulture) != expected));

        Assert.AreEqual(expected, Find(ComparisonOperator.Equal));
        Assert.AreEqual(others, Find(ComparisonOperator.NotEqual));

        string Find(ComparisonOperator comparison) =>
            string.Join(' ', Ids(SelectNotes("Id", new Comparison(compared, comparison, new ValueOperand(key), AreKeys: true))).Order());
    }

    // The database may write 1.5 as 1.50. An IRI never does.
    [TestMethod]
    [DataRow("Price", "1.5", "1")]
    [DataRow("Price", "1.50", "")]
    [DataRow("Price", "20", "2")]
    [DataRow("Price", "20.0", "")]
    [DataRow("Price", "300.25", "3")]
    [DataRow("Price", "abc", "")]
    [DataRow("Size", "0.5", "1")]
    [DataRow("Size", "0.50", "")]
    [DataRow("Size", "5E-1", "")]
    [DataRow("Size", "-1", "3")]
    [DataRow("Size", "-1.0", "")]
    [DataRow("Size", "abc", "")]
    public void Run_KeyWithAFraction_IsOnlyTheKeyThatIsWrittenSo(string column, string key, string expected)
    {
        ColumnOperand compared = new(new ColumnReference("t0", column));
        string others = string.Join(' ', Enumerable.Range(1, 3).Where(id => id.ToString(CultureInfo.InvariantCulture) != expected));

        Assert.AreEqual(expected, Find(ComparisonOperator.Equal));
        Assert.AreEqual(others, Find(ComparisonOperator.NotEqual));

        string Find(ComparisonOperator comparison) =>
            string.Join(' ', Ids(Select(["Id"], new Comparison(compared, comparison, new ValueOperand(key), AreKeys: true))).Order());
    }

    // Row 4 is no date-time, so it is in no answer.
    [TestMethod]
    [DataRow(ComparisonOperator.Equal, "2026-01-01T00:00:00", "1 5")]
    [DataRow(ComparisonOperator.Equal, "2026-01-01T01:00:00+01:00", "1 5")]
    [DataRow(ComparisonOperator.Equal, "2025-12-31T23:59:59.25Z", "6")]
    [DataRow(ComparisonOperator.NotEqual, "2026-01-01T00:00:00Z", "2 3 6")]
    [DataRow(ComparisonOperator.Less, "2026-02-01T00:00:00", "1 2 5 6")]
    [DataRow(ComparisonOperator.GreaterOrEqual, "2026-01-01T00:00:00", "1 2 3 5")]
    [DataRow(ComparisonOperator.Less, "soon", "")]
    public void Run_MomentsKeptAsTexts_AreComparedAsMoments(ComparisonOperator comparison, string moment, string expected)
    {
        Comparison condition = new(new ColumnOperand(new ColumnReference("t0", "Written")), comparison, new ValueOperand(moment), AreMoments: true);

        Assert.AreEqual(expected, string.Join(' ', Ids(SelectNotes("Id", condition)).Order()));
    }

    [TestMethod]
    [DataRow(ComparisonOperator.GreaterOrEqual, 1)]
    [DataRow(ComparisonOperator.Greater, 0)]
    public void Run_LargestMomentKeptAsText_IsComparedAsAMoment(ComparisonOperator comparison, int groups)
    {
        AggregateOutput last = new(AggregateFunction.Maximum, 0, IsDistinct: false);
        Comparison isEarly = new(new ColumnOperand(new ColumnReference("t0", "Id")), ComparisonOperator.Less, new ValueOperand(4L));
        RelationalQuery query = SelectNotes("Written", isEarly) with
        {
            Projection = [new RowCountOutput()],
            Grouping = [],
            GroupConditions = [new GroupCondition(last, comparison, new ValueOperand("2026-02-01T00:00:00"), AreMoments: true)],
        };

        Assert.HasCount(groups, Run(query));
    }

    [TestMethod]
    [DataRow(TextPlace.Anywhere, "se 'n'", true)]
    [DataRow(TextPlace.Anywhere, "SE", false)]
    [DataRow(TextPlace.Anywhere, "k%e", false)]
    [DataRow(TextPlace.Anywhere, "", true)]
    [DataRow(TextPlace.Start, "Käse", true)]
    [DataRow(TextPlace.Start, "käse", false)]
    [DataRow(TextPlace.Start, "äse", false)]
    [DataRow(TextPlace.Start, "", true)]
    [DataRow(TextPlace.End, "\"Co\"", true)]
    [DataRow(TextPlace.End, "\"co\"", false)]
    [DataRow(TextPlace.End, "\"Co\" ", false)]
    [DataRow(TextPlace.End, "", true)]
    public void Run_TextMatch_LooksAtEveryLetterAsItIs(TextPlace place, string part, bool isThere)
    {
        TextMatch match = new(place, new ColumnOperand(new ColumnReference("t0", "Name")), new ValueOperand(part));

        Assert.HasCount(isThere ? 1 : 0, Run(Select(["Id"], IdIs(1), match)));
        Assert.HasCount(isThere ? 0 : 1, Run(Select(["Id"], IdIs(1), new Not(match))));
    }

    [TestMethod]
    public void Run_ShortTextThatOnlyLacksASpace_DoesNotEndWithTheLongerOne()
    {
        Operand whole = new JoinedTextOperand([new ValueOperand("b")]);

        Assert.IsEmpty(Run(Select(["Id"], IdIs(1), new TextMatch(TextPlace.End, whole, new ValueOperand("b ")))));
        Assert.IsEmpty(Run(Select(["Id"], IdIs(1), new TextMatch(TextPlace.End, whole, new ValueOperand("ab")))));
    }

    [TestMethod]
    public void Run_MadeTexts_ChangeEveryLetterAndKeepTheirLength()
    {
        Operand name = new ColumnOperand(new ColumnReference("t0", "Name"));
        Operand twice = new JoinedTextOperand([name, new ValueOperand(" & "), name]);
        RelationalQuery query = Select(["Id", "Id", "Id"], new HasValue(new ColumnReference("t0", "Name")));
        Slot[] slots = [new TextSlot(new LetterCaseOperand(name, IsUpper: true)), new TextSlot(new LetterCaseOperand(name, IsUpper: false)), new TextSlot(twice)];
        SelectBlock made = query.Blocks[0] with { Slots = slots };
        SelectBlock empty = made with { Slots = [new EmptyTextSlot(), new EmptyTextSlot(), new EmptyTextSlot()] };

        IReadOnlyList<object?>[] rows = Run(query with { Blocks = [empty, made, empty], Order = [new OutputOrder(new SlotOutput(0), IsDescending: false)] });

        Assert.HasCount(3, rows);
        Assert.IsNull(rows[0][0]);
        CollectionAssert.AreEqual(new object[] { "KÄSE 'N' \"CO\"", "käse 'n' \"co\"", "Käse 'n' \"Co\" & Käse 'n' \"Co\"" }, rows[1].ToArray());
        Assert.AreEqual(20_003, ((string)rows[2][2]!).Length);
    }

    [TestMethod]
    public void Run_Arithmetic_KeepsEveryDigitAndTheKind()
    {
        Operand id = new ColumnOperand(new ColumnReference("t0", "Id"));
        Operand price = new ColumnOperand(new ColumnReference("t0", "Price"));
        Operand size = new ColumnOperand(new ColumnReference("t0", "Size"));
        ArithmeticOperand[] numbers =
        [
            new(id, ArithmeticOperator.Add, new ValueOperand(5_000_000_000L), NumberKind.Whole),
            new(price, ArithmeticOperator.Multiply, new ValueOperand(0.00001m), NumberKind.Exact),
            new(new ValueOperand(0.1m), ArithmeticOperator.Multiply, id, NumberKind.Exact),
            new(id, ArithmeticOperator.Divide, new ValueOperand(8L), NumberKind.Exact),
            new(size, ArithmeticOperator.Subtract, price, NumberKind.Real),
            new(id, ArithmeticOperator.Divide, new ArithmeticOperand(id, ArithmeticOperator.Subtract, new ValueOperand(3L), NumberKind.Whole), NumberKind.Exact),
        ];
        RelationalQuery query = Select(["Id", "Id", "Id", "Id", "Id", "Id"], IdIs(3));
        SelectBlock made = query.Blocks[0] with { Slots = [.. numbers.Select(number => new NumberSlot(number))] };
        SelectBlock empty = made with { Slots = [.. numbers.Select(number => new EmptyNumberSlot(number.Kind))] };

        IReadOnlyList<object?>[] rows = Run(query with { Blocks = [empty, made], Order = [new OutputOrder(new SlotOutput(0), IsDescending: false)] });

        Assert.IsTrue(rows[0].All(value => value is null));
        CollectionAssert.AreEqual(new object?[] { 5_000_000_003L, 0.0030025m, 0.3m, 0.375m, -301.25, null }, rows[1].ToArray());
    }

    // The text has a character that takes two places in UTF-16, and a space at its end.
    [TestMethod]
    [DataRow(1L, null, "a😀b ")]
    [DataRow(2L, null, "😀b ")]
    [DataRow(2L, 1L, "😀")]
    [DataRow(0L, 2L, "a")]
    [DataRow(-5L, 3L, "")]
    [DataRow(-5L, null, "a😀b ")]
    [DataRow(3L, -1L, "")]
    [DataRow(4L, 100L, " ")]
    [DataRow(9L, 2L, "")]
    [DataRow(9_000_000_000L, 9_000_000_000L, "")]
    [DataRow(2L, long.MaxValue, "😀b ")]
    [DataRow(long.MaxValue, null, "")]
    [DataRow(long.MinValue, long.MaxValue, "")]
    public void Run_Substring_TakesThePlacesThatAreThere(long start, long? length, string expected)
    {
        SubstringOperand part = new(new ValueOperand("a😀b "), new ValueOperand(start), length is null ? null : new ValueOperand(length));

        Assert.AreEqual(expected, RunSlots(1, new TextSlot(part))[0]);
    }

    [TestMethod]
    public void Run_TextLength_CountsEveryCharacterOnce()
    {
        ColumnOperand name = new(new ColumnReference("t0", "Name"));

        CollectionAssert.AreEqual(new object[] { 13L, 4L, 0L }, RunSlots(1, Length(name), Length(new ValueOperand("a😀b ")), Length(new ValueOperand(""))));
        CollectionAssert.AreEqual(new object[] { 10_000L }, RunSlots(3, Length(name)));

        static NumberSlot Length(Operand text) => new(new TextLengthOperand(text));
    }

    [TestMethod]
    public void Run_AbsoluteAndRounded_KeepTheKindAndRoundHalvesUp()
    {
        ColumnOperand id = new(new ColumnReference("t0", "Id"));
        ColumnOperand price = new(new ColumnReference("t0", "Price"));
        ColumnOperand size = new(new ColumnReference("t0", "Size"));
        ArithmeticOperand less = new(price, ArithmeticOperator.Subtract, new ValueOperand(4m), NumberKind.Exact);

        CollectionAssert.AreEqual(
            new object[] { 2m, -2m, 2.5m, 1L, 1.0, 0.0, 7L },
            RunSlots(
                1,
                new NumberSlot(new RoundedOperand(price, NumberKind.Exact)),
                new NumberSlot(new RoundedOperand(less, NumberKind.Exact)),
                new NumberSlot(new AbsoluteOperand(less, NumberKind.Exact)),
                new NumberSlot(new AbsoluteOperand(id, NumberKind.Whole)),
                new NumberSlot(new RoundedOperand(size, NumberKind.Real)),
                new NumberSlot(new RoundedOperand(new ValueOperand(-0.5), NumberKind.Real)),
                new NumberSlot(new FixedNumberOperand(new ValueOperand(7L), NumberKind.Whole))));
        CollectionAssert.AreEqual(new object[] { 1.0 }, RunSlots(3, new NumberSlot(new AbsoluteOperand(size, NumberKind.Real))));
    }

    [TestMethod]
    [DataRow("Day", 2025L, 3L, 4L)]
    [DataRow("At", 2025L, 3L, 4L)]
    public void Run_DateParts_AreWholeNumbers(string column, long year, long month, long day)
    {
        ColumnOperand date = new(new ColumnReference("t0", column));

        CollectionAssert.AreEqual(
            new object[] { year, month, day },
            RunSlots(3, [.. Enum.GetValues<DatePart>().Select(part => new NumberSlot(new DatePartOperand(date, part)))]));
    }

    // IF and COALESCE reach a provider as one block for each case, and the numbers of all blocks share a slot.
    [TestMethod]
    public void Run_CasesInBlocksOfTheirOwn_AddUpInOneSlot()
    {
        ColumnOperand id = new(new ColumnReference("t0", "Id"));
        Comparison isLarge = new(id, ComparisonOperator.Greater, new ValueOperand(1L));
        SelectBlock block = Select(["Id"]).Blocks[0];
        SelectBlock[] blocks =
        [
            block with { Conditions = [isLarge], Slots = [new ColumnSlot(id.Column), new ColumnSlot(new ColumnReference("t0", "Price"))] },
            block with { Conditions = [new Not(isLarge)], Slots = [new ColumnSlot(id.Column), new NumberSlot(new FixedNumberOperand(new ValueOperand(0.5m), NumberKind.Exact))] },
        ];

        RelationalQuery query = Select(["Id"]) with { Blocks = blocks, Projection = [new AggregateOutput(AggregateFunction.Sum, 1, IsDistinct: false)], Grouping = [] };

        Assert.AreEqual(320.75m, Run(query).Single()[0]);
    }

    [TestMethod]
    [DataRow("Price", NumberKind.Exact, 320.25)]
    [DataRow("Size", NumberKind.Real, 1.0)]
    public void Run_FixedZeroInTheSlotOfAColumn_IsAddedToItsNumbers(string column, NumberKind kind, double expected)
    {
        ColumnOperand id = new(new ColumnReference("t0", "Id"));
        Comparison isLarge = new(id, ComparisonOperator.Greater, new ValueOperand(1L));
        SelectBlock block = Select(["Id"]).Blocks[0];
        ValueOperand zero = new(kind == NumberKind.Real ? 0.0 : 0m);
        SelectBlock[] blocks =
        [
            block with { Conditions = [isLarge], Slots = [new ColumnSlot(id.Column), new ColumnSlot(new ColumnReference("t0", column))] },
            block with { Conditions = [new Not(isLarge)], Slots = [new ColumnSlot(id.Column), new NumberSlot(new FixedNumberOperand(zero, kind))] },
        ];

        RelationalQuery query = Select(["Id"]) with { Blocks = blocks, Projection = [new AggregateOutput(AggregateFunction.Sum, 1, IsDistinct: false)], Grouping = [] };

        Assert.AreEqual(expected, Convert.ToDouble(Run(query).Single()[0], System.Globalization.CultureInfo.InvariantCulture));
    }

    [TestMethod]
    public void Run_ComparedCalculation_IsExactAndNeverFitsADivisionByZero()
    {
        Operand id = new ColumnOperand(new ColumnReference("t0", "Id"));
        ArithmeticOperand tenth = new(id, ArithmeticOperator.Multiply, new ValueOperand(0.1m), NumberKind.Exact);
        ArithmeticOperand half = new(id, ArithmeticOperator.Divide, new ArithmeticOperand(id, ArithmeticOperator.Subtract, new ValueOperand(2L), NumberKind.Whole), NumberKind.Exact);

        CollectionAssert.AreEqual(new object[] { 3L }, Ids(Select(["Id"], new Comparison(tenth, ComparisonOperator.Equal, new ValueOperand(0.3m)))));
        CollectionAssert.AreEqual(new object[] { 3L }, Ids(Select(["Id"], new Comparison(half, ComparisonOperator.Greater, new ValueOperand(0L)))));
        CollectionAssert.AreEqual(new object[] { 1L }, Ids(Select(["Id"], new Comparison(half, ComparisonOperator.LessOrEqual, new ValueOperand(0L)))));
    }

    [TestMethod]
    public void Run_EitherOr_FindsBoth()
    {
        RelationalQuery query = Select(["Id"], new AnyOf([IdIs(1), new AllOf([IdIs(3), Compare("IsOpen", true)]), new AllOf([IdIs(2), Compare("IsOpen", true)])]));

        CollectionAssert.AreEquivalent(new object[] { 1L, 3L }, Ids(query));
    }

    [TestMethod]
    public void Run_NumberSlotThatOnlyOneBlockFills_IsAWholeNumber()
    {
        SelectBlock block = Select(["Id"], IdIs(1)).Blocks[0];
        SelectBlock[] blocks = [.. new int?[] { null, null, 7 }.Select(number => block with { Slots = [new ConstantSlot(number)] })];

        CollectionAssert.AreEquivalent(new object?[] { null, 7L }, Ids(Select(["Id"]) with { Blocks = blocks }));
    }

    [TestMethod]
    public void Run_StoppedHalfway_LeavesTheSessionUsable()
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        _ = session.Run(Select(["Id"]), CancellationToken.None).First();

        Assert.HasCount(3, session.Run(Select(["Id"]), CancellationToken.None));
    }

    [TestMethod]
    public void Run_Cancelled_Throws()
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        Assert.ThrowsExactly<OperationCanceledException>(() => session.Run(Select(["Id"]), new CancellationToken(canceled: true)).ToArray());
    }

    [TestMethod]
    [Timeout(120_000)]
    public void Run_CancelledWhileItWaits_StopsAndLeavesTheSessionUsable()
    {
        const int MoreThanAnyDatabaseCanFinish = 24;
        RelationalQuery endless = CountCombinations(MoreThanAnyDatabaseCanFinish);
        using IDatabaseSession session = Provider.Open(ConnectionInformation);
        using CancellationTokenSource cancellation = new();
        Stopwatch time = Stopwatch.StartNew();
        double cancelledAt = 0;
        TimeSpan workBefore = Environment.CpuUsage.TotalTime;

        // A thread of its own. A timer waits for the shared pool, which other tests can fill for many seconds.
        Thread canceller = new(() =>
        {
            Thread.Sleep(TimeSpan.FromSeconds(2));
            cancelledAt = time.Elapsed.TotalSeconds;
            cancellation.Cancel();
        })
        { IsBackground = true };
        canceller.Start();

        Assert.ThrowsExactly<OperationCanceledException>(() => session.Run(endless, cancellation.Token).ToArray());

        double endedAt = time.Elapsed.TotalSeconds;
        double work = (Environment.CpuUsage.TotalTime - workBefore).TotalSeconds;
        canceller.Join();

        // Should this fail once more, the message says whether the cancel came late or the stop took long, and whether
        // this program was working meanwhile.
        Assert.IsInRange(1.5, 30, endedAt, $"Cancelled after {cancelledAt:F1} s, ended after {endedAt:F1} s, with {work:F1} s of processor time.");
        Assert.HasCount(3, session.Run(Select(["Id"]), CancellationToken.None));
    }

    // Some of these questions end just before they are cancelled, and some just after. The next one must not notice.
    [TestMethod]
    [Timeout(120_000)]
    public void Run_CancelledAtAnyMoment_NeverStopsTheNextQuestion()
    {
        const int SomeMilliseconds = 8;
        RelationalQuery quick = CountCombinations(SomeMilliseconds);
        RelationalQuery next = Select(["Id"]);
        using IDatabaseSession session = Provider.Open(ConnectionInformation);
        long expected = (long)session.Run(quick, CancellationToken.None).Single()[0]!;

        for (int milliseconds = 0; milliseconds < 40; milliseconds++)
        {
            using CancellationTokenSource cancellation = new(milliseconds);
            try
            {
                Assert.AreEqual(expected, session.Run(quick, cancellation.Token).Single()[0]);
            }
            catch (OperationCanceledException)
            {
                // It was in time.
            }

            Assert.HasCount(3, session.Run(next, CancellationToken.None));
        }
    }

    [TestMethod]
    public void Run_UnknownColumn_SaysWhatTheDatabaseSaid()
    {
        DatabaseException exception = Assert.ThrowsExactly<DatabaseException>(() => Run(Select(["Missing"])));

        Assert.Contains("Missing", exception.Message);
    }

    [TestMethod]
    public void Open_ManySessionsAtOnce_Work()
    {
        int[] counts = new int[20];

        Parallel.For(0, counts.Length, index => counts[index] = Run(Select(["Id"])).Length);

        Assert.IsTrue(counts.All(count => count == 3));
    }

    [TestMethod]
    public void HoldsTexts_TellsColumnsOfTextsFromOthers()
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);
        TableName notes = new(null, "ScOWL Note");

        Assert.IsTrue(session.HoldsTexts(notes, "Written"));
        Assert.IsTrue(session.HoldsTexts(FindTable(), "Name"));
        Assert.IsFalse(session.HoldsTexts(notes, "Id"));
        Assert.IsFalse(session.HoldsTexts(FindTable(), "Price"));
        Assert.IsFalse(session.HoldsTexts(FindTable(), "Size"));
        Assert.IsFalse(session.HoldsTexts(notes, "Missing"));
    }

    [TestMethod]
    [DataRow("SELECT ?n { ?n ex:written ?w FILTER(?w > 10) }")]
    [DataRow("SELECT ?n { ?n ex:written ?w FILTER(?w = 10) }")]
    [DataRow("SELECT ?n { ?n ex:written ?w ; ex:number ?i FILTER(?w < ?i) }")]
    [DataRow("SELECT ?n { ?n ex:written ?w } ORDER BY ?w")]
    [DataRow("SELECT (MIN(?w) AS ?m) { ?n ex:written ?w }")]
    [DataRow("SELECT (MAX(?w) AS ?m) { ?n ex:written ?w }")]
    [DataRow("SELECT (SUM(?w) AS ?m) { ?n ex:written ?w }")]
    [DataRow("SELECT (AVG(?w) AS ?m) { ?n ex:written ?w }")]
    [DataRow("SELECT ?n (COUNT(?w) AS ?c) { ?n ex:written ?w } GROUP BY ?n HAVING (MAX(?w) > 1)")]
    [DataRow("SELECT ?n { ?n ex:written ?w FILTER(?w + 0 < 10) }")]
    [DataRow("SELECT ?d { ?n ex:written ?w BIND(ABS(?w) AS ?d) }")]
    [DataRow("SELECT ?n { ?n ex:number ?i FILTER EXISTS { ?n ex:written ?w FILTER(?w > 10) } }")]
    [DataRow("SELECT ?n { ?n ex:number ?i OPTIONAL { ?n ex:written ?w } } ORDER BY ?w")]
    [DataRow("SELECT ?n { ?n ex:ranged ?w FILTER(?w > 10) }")]
    [DataRow("SELECT (FLOOR(?w) AS ?v) { ?n ex:written ?w }")]
    [DataRow("SELECT (CEIL(?w) AS ?v) { ?n ex:ranged ?w }")]
    [DataRow("SELECT (xsd:integer(?w) AS ?v) { ?n ex:written ?w }")]
    [DataRow("SELECT (xsd:decimal(?w) AS ?v) { ?n ex:written ?w }")]
    [DataRow("SELECT (xsd:double(?w) AS ?v) { ?n ex:ranged ?w }")]
    public void Answer_TextsUsedAsNumbers_IsRefusedAndNamesTheColumn(string question)
    {
        QuestionPlan plan = PlanOfNotes(question);
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        QuestionException exception = Assert.ThrowsExactly<QuestionException>(() => QuestionAnswerer.Answer(plan, session, CancellationToken.None));

        Assert.Contains("column Written of the table ScOWL Note", exception.Message);
    }

    [TestMethod]
    public void Answer_NumbersBesideSuchTexts_AreStillAnswered()
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        string[] sorted = Answers(session, "SELECT ?i { ?n ex:number ?i ; ex:written ?w FILTER(?i > 2) } ORDER BY DESC(?i)");

        CollectionAssert.AreEqual(new[] { "6", "5", "4", "3" }, sorted);
        // A date is no number, so the texts cannot be answered as the numbers that the mapping calls them.
        Assert.ThrowsExactly<QuestionException>(() => Answers(session, "SELECT ?w { ?n ex:written ?w }"));
        CollectionAssert.AreEqual(new[] { "6" }, Answers(session, "SELECT (COUNT(?w) AS ?c) { ?n ex:written ?w }"));
    }

    // Price is 1.50, 20.00 and 300.25, and Size is 0.5, 2 and -1.
    [TestMethod]
    [DataRow("FLOOR(?price)", "1 20 300")]
    [DataRow("CEIL(?price)", "2 20 301")]
    [DataRow("FLOOR(0 - ?price)", "-2 -20 -301")]
    [DataRow("CEIL(0 - ?price)", "-1 -20 -300")]
    [DataRow("FLOOR(?size)", "0 2 -1")]
    [DataRow("CEIL(?size)", "1 2 -1")]
    [DataRow("FLOOR(?i)", "1 2 3")]
    [DataRow("xsd:integer(?price)", "1 20 300")]
    [DataRow("xsd:integer(0 - ?price)", "-1 -20 -300")]
    [DataRow("xsd:integer(?size)", "0 2 -1")]
    [DataRow("xsd:decimal(?i)", "1 2 3")]
    [DataRow("xsd:double(?price)", "1.5 20 300.25")]
    [DataRow("xsd:double(?i) / 2", "0.5 1 1.5")]
    public void Answer_RoundedAndConvertedNumbers_AreTheStandardOnes(string value, string expected)
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        string[] answer = Answers(session, $"SELECT ({value} AS ?v) {{ ?t ex:id ?i ; ex:price ?price ; ex:size ?size }} ORDER BY ?i");

        CollectionAssert.AreEqual(expected.Split(' '), answer.Select(Shorten).ToArray());
    }

    // The declared type says whole numbers, but Price is 1.50, 20.00 and 300.25, and Size is 0.5, 2 and -1.
    [TestMethod]
    [DataRow("FLOOR(?price)", "1 20 300")]
    [DataRow("CEIL(?price)", "2 20 301")]
    [DataRow("xsd:integer(?price)", "1 20 300")]
    [DataRow("FLOOR(?size)", "0 2 -1")]
    [DataRow("CEIL(?size)", "1 2 -1")]
    [DataRow("xsd:integer(?size)", "0 2 -1")]
    [DataRow("FLOOR(FLOOR(?price))", "1 20 300")]
    public void Answer_FractionInAColumnOfWholeNumbers_IsRoundedAway(string value, string expected)
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        string[] answer = Answers(session, $"SELECT ({value} AS ?v) {{ ?t ex:id ?i ; ex:priceAsWhole ?price ; ex:sizeAsWhole ?size }} ORDER BY ?i");

        CollectionAssert.AreEqual(expected.Split(' '), answer.Select(Shorten).ToArray());
    }

    [TestMethod]
    [DataRow("xsd:string(?v)", "anyPrice")]
    [DataRow("xsd:string(?v)", "priceAsText")]
    [DataRow("xsd:string(?v)", "anyOpen")]
    [DataRow("xsd:string(?v)", "anyAt")]
    [DataRow("xsd:string(UCASE(?v))", "anyOpen")]
    [DataRow("xsd:integer(?v)", "priceAsText")]
    public void Answer_ConversionOfAColumnThatHoldsNoTexts_IsRefused(string value, string property)
    {
        QuestionPlan plan = PlanOfNotes($"SELECT ({value} AS ?r) {{ ?t ex:{property} ?v }}");
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        QuestionException exception = Assert.ThrowsExactly<QuestionException>(() => QuestionAnswerer.Answer(plan, session, CancellationToken.None));

        Assert.Contains("of the table ScOWL Thing does not hold texts", exception.Message);
    }

    [TestMethod]
    public void Answer_Replace_TellsCapitalsFromSmallLetters()
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        CollectionAssert.AreEqual(new[] { "Käse 'n' \"Dough\"" }, Answers(session, "SELECT (REPLACE(?n, \"Co\", \"Dough\") AS ?v) { ?t ex:id 1 ; ex:name ?n }"));
        CollectionAssert.AreEqual(new[] { "Käse 'n' \"Co\"" }, Answers(session, "SELECT (REPLACE(?n, \"co\", \"x\") AS ?v) { ?t ex:id 1 ; ex:name ?n }"));
        CollectionAssert.AreEqual(new[] { "Kse'n'\"Co\"" }, Answers(session, "SELECT (REPLACE(REPLACE(?n, \" \", \"\"), \"ä\", \"\") AS ?v) { ?t ex:id 1 ; ex:name ?n }"));
        CollectionAssert.AreEqual(new[] { "1" }, Answers(session, "SELECT ?i { ?t ex:id ?i ; ex:name ?n FILTER(REPLACE(?n, \"Käse\", \"Bread\") = \"Bread 'n' \\\"Co\\\"\") }"));
    }

    [TestMethod]
    public void Answer_TextOfAText_IsThatText()
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        CollectionAssert.AreEqual(new[] { "soon" }, Answers(session, "SELECT (xsd:string(?w) AS ?v) { ?n ex:textId 4 ; ex:text ?w }"));
        CollectionAssert.AreEqual(new[] { "Käse 'n' \"Co\"" }, Answers(session, "SELECT (xsd:string(?n) AS ?v) { ?t ex:id 1 ; ex:anyName ?n }"));
    }

    // Each text is made of the word soon or of a part of a date, so no database needs other rows.
    [TestMethod]
    [DataRow("xsd:integer", "SUBSTR(?w, 1, 4)", "2026")]
    [DataRow("xsd:integer", "CONCAT(\" -\", SUBSTR(?w, 6, 2), \" \")", "-1")]
    [DataRow("xsd:integer", "CONCAT(\"+\", SUBSTR(?w, 1, 4))", "2026")]
    [DataRow("xsd:decimal", "CONCAT(SUBSTR(?w, 9, 2), \".50\")", "1.5")]
    [DataRow("xsd:decimal", "CONCAT(\".\", SUBSTR(?w, 1, 4))", "0.2026")]
    [DataRow("xsd:decimal", "CONCAT(SUBSTR(?w, 1, 0), \".0000000001\")", "0.0000000001")]
    [DataRow("xsd:decimal", "CONCAT(SUBSTR(?w, 1, 4), \".0000000001\")", "2026.0000000001")]
    [DataRow("xsd:integer", "CONCAT(SUBSTR(?w, 1, 4), \"12345678901234\")", "202612345678901234")]
    [DataRow("xsd:integer", "?w", "")]
    [DataRow("xsd:decimal", "?w", "")]
    [DataRow("xsd:integer", "CONCAT(SUBSTR(?w, 1, 4), \".0\")", "")]
    [DataRow("xsd:integer", "CONCAT(SUBSTR(?w, 1, 4), \"x\")", "")]
    [DataRow("xsd:integer", "SUBSTR(?w, 1, 0)", "")]
    [DataRow("xsd:integer", "CONCAT(\"+\", SUBSTR(?w, 1, 0))", "")]
    [DataRow("xsd:decimal", "CONCAT(\".\", SUBSTR(?w, 1, 0))", "")]
    [DataRow("xsd:decimal", "CONCAT(SUBSTR(?w, 1, 4), \".1.\")", "")]
    [DataRow("xsd:integer", "CONCAT(SUBSTR(?w, 1, 4), \"000000000000000\")", "")]
    public void Answer_TextConvertedToANumber_IsThatNumberOrNone(string datatype, string text, string expected)
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);
        QuestionPlan plan = PlanOfNotes($"SELECT ({datatype}({text}) AS ?v) {{ ?n ex:textId 1 ; ex:text ?w }}");
        if (datatype == "xsd:decimal" ? !ConvertsTextsToDecimals : !ConvertsTexts)
        {
            DatabaseException refusal = Assert.ThrowsExactly<DatabaseException>(() => QuestionAnswerer.Answer(plan, session, CancellationToken.None).ToArray());
            Assert.Contains($"cannot convert a text from the database to {datatype}", refusal.Message);
            return;
        }

        RdfTerm? answer = QuestionAnswerer.Answer(plan, session, CancellationToken.None).Single()[0];

        Assert.AreEqual(expected, answer is Literal number ? Shorten(number.Text) : string.Empty);
    }

    // The word soon is no number, and no database may make 0 of it.
    [TestMethod]
    public void Answer_TextThatIsNoNumber_GivesNoValue()
    {
        if (!ConvertsTexts)
        {
            return;
        }

        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        string[] none = Answers(session, "SELECT ?i { ?n ex:textId ?i ; ex:text ?w BIND(xsd:integer(?w) AS ?v) FILTER(!BOUND(?v)) } ORDER BY ?i");

        CollectionAssert.AreEqual(new[] { "1", "2", "3", "4", "5", "6" }, none);
    }

    private static string Shorten(string number) =>
        decimal.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture).ToString("0.##########", CultureInfo.InvariantCulture);

    private static QuestionPlan PlanOfNotes(string question)
    {
        OntologyGraph graph = OntologyText.Merge(NumbersKeptAsTexts, Things);
        QuestionPlanner planner = new(OntologyModel.Build(graph), R2rmlReader.Read(graph));
        return planner.Plan(SparqlParser.Parse($"PREFIX ex: <http://example.com/> PREFIX xsd: <http://www.w3.org/2001/XMLSchema#> {question}"));
    }

    // Prices are 1.50, 20.00 and 300.25, and the first and last things are open.
    [TestMethod]
    [DataRow("SELECT ?total { { SELECT ?open (SUM(?p) AS ?total) { ?t ex:anyOpen ?open ; ex:price ?p } GROUP BY ?open } } ORDER BY ?total", "20 301.75")]
    [DataRow("SELECT ?i { { SELECT (AVG(?p) AS ?average) { ?t ex:price ?p } } ?t ex:id ?i ; ex:price ?price FILTER(?price > ?average) }", "3")]
    [DataRow("SELECT ?i { ?t ex:id ?i { SELECT ?t (MAX(?p) AS ?most) { ?t ex:price ?p } GROUP BY ?t } FILTER(?most > 10) } ORDER BY ?i", "2 3")]
    [DataRow("SELECT (AVG(?n) AS ?a) { { SELECT ?open (COUNT(?t) AS ?n) { ?t ex:anyOpen ?open } GROUP BY ?open } }", "1.5")]
    [DataRow("SELECT (SUM(?n) AS ?all) { { SELECT ?open (COUNT(*) AS ?n) { ?t ex:anyOpen ?open } GROUP BY ?open HAVING(COUNT(*) > 1) } }", "2")]
    [DataRow("SELECT ?i { { SELECT (SUM(?p) AS ?none) { ?t ex:price ?p FILTER(?p > 1000) } } ?t ex:id ?i FILTER(?i > ?none) } ORDER BY ?i", "1 2 3")]
    [DataRow("SELECT ?i { { SELECT DISTINCT ?t { ?t ex:price ?p FILTER(?p > 10) } } ?t ex:id ?i } ORDER BY ?i", "2 3")]
    [DataRow("SELECT ?name { { SELECT DISTINCT ?t ?name { ?t ex:name ?name } } ?t ex:id 1 }", "Käse 'n' \"Co\"")]
    public void Answer_SelectInsideAQuestion_IsAnsweredByItself(string question, string expected)
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        string[] answers = Answers(session, question);

        Assert.AreEqual(expected, string.Join(' ', answers.Select(answer => answer.Contains('.') ? Shorten(answer) : answer)));
    }

    // Name is a column of texts without a datatype. The database would compare it with a number as texts, or make 0 of it.
    [TestMethod]
    [DataRow("SELECT ?t { ?t ex:anyName ?n FILTER(?n > 9) }")]
    [DataRow("SELECT ?t { ?t ex:anyName ?n FILTER(9 > ?n) }")]
    [DataRow("SELECT ?t { ?t ex:anyName ?n FILTER(?n IN (1, 2)) }")]
    [DataRow("SELECT ?t { ?t ex:anyName 9 }")]
    [DataRow("SELECT ?t { ?t ex:anyName ?n VALUES ?n { 9 } }")]
    [DataRow("SELECT (SUM(?n) AS ?v) { ?t ex:anyName ?n }")]
    [DataRow("SELECT ?t { ?t ex:anyName ?n } GROUP BY ?t HAVING(MIN(?n) > 9)")]
    public void Answer_TextColumnWithoutADatatypeUsedAsANumber_IsRefused(string question)
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);
        QuestionPlan plan = PlanOfNotes(question);

        QuestionException exception = Assert.ThrowsExactly<QuestionException>(() => QuestionAnswerer.Answer(plan, session, CancellationToken.None));

        Assert.Contains("column Name of the table ScOWL Thing holds texts", exception.Message);
    }

    // Calculating needs no database to know this: a column without a datatype is not one to calculate with.
    [TestMethod]
    [DataRow("SELECT ?v { ?t ex:anyName ?n BIND(?n + 1 AS ?v) }")]
    [DataRow("SELECT (?n * 2 AS ?v) { ?t ex:anyName ?n }")]
    [DataRow("SELECT (ABS(?n) AS ?v) { ?t ex:anyName ?n }")]
    [DataRow("SELECT (CEIL(?n) AS ?v) { ?t ex:anyName ?n }")]
    public void Plan_CalculationWithAColumnWithoutADatatype_IsRefused(string question)
    {
        QuestionException exception = Assert.ThrowsExactly<QuestionException>(() => PlanOfNotes(question));

        Assert.Contains("values that the ontology files call numbers", exception.Message);
    }

    [TestMethod]
    [DataRow("SELECT ?i { ?t ex:id ?i ; ex:anyPrice ?p FILTER(?p > 9) } ORDER BY ?i", 2)]
    [DataRow("SELECT ?i { ?t ex:id ?i ; ex:anyName ?n } ORDER BY ?n", 2)]
    public void Answer_ColumnsWithoutADatatypeUsedAsWhatTheyHold_AreStillAnswered(string question, int count)
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        Assert.HasCount(count, Answers(session, question));
    }

    // The rows of AF-0005: a number that is no truth value, and a text that is no number.
    [TestMethod]
    [DataRow("SELECT ?v { ?t ex:wrongFlag ?v }", "column Id of the table ScOWL Thing holds '")]
    [DataRow("SELECT ?v { ?t ex:wrongNumber ?v }", "column Name of the table ScOWL Thing holds '")]
    [DataRow("SELECT ?v { ?t ex:wrongMoment ?v }", "column Id of the table ScOWL Thing holds '")]
    public void Answer_ValueThatIsNoneOfItsDatatype_IsRefused(string question, string expected)
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);
        QuestionPlan plan = PlanOfNotes(question);

        QuestionException exception = Assert.ThrowsExactly<QuestionException>(
            () => QuestionAnswerer.Answer(plan, session, CancellationToken.None).ToList());

        Assert.Contains(expected, exception.Message);
    }

    private static string[] Answers(IDatabaseSession session, string question) =>
        [.. QuestionAnswerer.Answer(PlanOfNotes(question), session, CancellationToken.None).Select(answer => ((Literal)answer[0]!).Text)];

    private static Comparison IdIs(long id) => Compare("Id", id);

    private static Comparison Compare(string column, object value) =>
        new(new ColumnOperand(new ColumnReference("t0", column)), ComparisonOperator.Equal, new ValueOperand(value));

    private RelationalQuery Select(string[] columns, params Condition[] conditions)
    {
        Slot[] slots = [.. columns.Select(column => new ColumnSlot(new ColumnReference("t0", column)))];
        SelectBlock block = new([new TableUse(FindTable(), "t0")], conditions, slots);
        return new RelationalQuery([block], [.. Enumerable.Range(0, slots.Length).Select(slot => new SlotOutput(slot))], null, [], false, [], 0, null);
    }

    // The condition needs a value of every table, so a database has to go through the combinations: three times as many for each table.
    private RelationalQuery CountCombinations(int tableCount)
    {
        RelationalQuery query = Select(["Id"]);
        TableUse[] tables = [.. Enumerable.Range(0, tableCount).Select(number => new TableUse(query.Blocks[0].Tables[0].Table, $"t{number}"))];
        Operand sum = tables
            .Select(Operand (table) => new ColumnOperand(new ColumnReference(table.Alias, "Id")))
            .Aggregate((left, right) => new ArithmeticOperand(left, ArithmeticOperator.Add, right, NumberKind.Whole));
        long almostTheLargest = (3L * tableCount) - 1;
        Comparison condition = new(sum, ComparisonOperator.Equal, new ValueOperand(almostTheLargest));
        return query with { Blocks = [query.Blocks[0] with { Tables = tables, Conditions = [condition] }], Projection = [new RowCountOutput()], Grouping = [] };
    }

    private RelationalQuery SelectNotes(string column, Condition condition)
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);
        TableName notes = session.ReadColumns().First(found => found.Table.Name == "ScOWL Note").Table;
        SelectBlock block = new([new TableUse(notes, "t0")], [condition], [new ColumnSlot(new ColumnReference("t0", column))]);
        return new RelationalQuery([block], [new SlotOutput(0)], null, [], false, [], 0, null);
    }

    private object?[] RunSlots(long id, params Slot[] slots)
    {
        RelationalQuery query = Select(["Id"], IdIs(id));
        SelectBlock[] blocks = [query.Blocks[0] with { Slots = slots }];
        return [.. Run(query with { Blocks = blocks, Projection = [.. Enumerable.Range(0, slots.Length).Select(slot => new SlotOutput(slot))] }).Single()];
    }

    private TableName FindTable()
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);
        return session.ReadColumns().First(column => column.Table.Name == TableNameText).Table;
    }

    private void AssertFinds(long id, string column, object value) =>
        CollectionAssert.AreEqual(new object[] { id }, Ids(Select(["Id"], Compare(column, value))));

    private object?[] Ids(RelationalQuery query) => [.. Run(query).Select(row => row[0])];

    private IReadOnlyList<object?>[] Run(RelationalQuery query)
    {
        using IDatabaseSession session = Provider.Open(ConnectionInformation);
        return session.Run(query, CancellationToken.None).ToArray();
    }
}
