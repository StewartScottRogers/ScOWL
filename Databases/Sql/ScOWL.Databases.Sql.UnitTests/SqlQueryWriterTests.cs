using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sql;

[TestClass]
public sealed class SqlQueryWriterTests
{
    private static readonly TableName Store = new("Sales", "Store");
    private static readonly ColumnReference Name = new("t0", "Name");

    [TestMethod]
    public void Write_ValuesFromTheQuestion_NeverReachTheText()
    {
        Comparison comparison = new(new ColumnOperand(Name), ComparisonOperator.Equal, new ValueOperand("'; DROP TABLE x"));

        SqlStatement statement = Write(CreateQuery(comparison));

        Assert.DoesNotContain("DROP", statement.Text);
        CollectionAssert.AreEqual(new object[] { "'; DROP TABLE x" }, statement.Parameters.ToArray());
        Assert.Contains("WHERE t0.<Name> = ?", statement.Text);
    }

    [TestMethod]
    public void Write_TwoBlocks_AreAUnionInTheOrderOfTheirParameters()
    {
        SelectBlock first = CreateBlock(new Comparison(new ValueOperand(1L), ComparisonOperator.Less, new ColumnOperand(Name)));
        SelectBlock second = CreateBlock(new HasValue(Name)) with { Slots = [new EmptySlot(Store, "Name")] };

        SqlStatement statement = Write(new RelationalQuery([first, second], [new SlotOutput(0)], null, [], true, [new OutputOrder(new SlotOutput(0), true)], 0, null));

        Assert.AreEqual(
            """
            SELECT DISTINCT q.s0
            FROM (
            SELECT DISTINCT t0.<Name> AS s0
            FROM <Sales>.<Store> AS t0
            WHERE ? < t0.<Name>
            UNION
            SELECT DISTINCT (SELECT e.<Name> FROM <Sales>.<Store> AS e WHERE 1 = 0) AS s0
            FROM <Sales>.<Store> AS t0
            WHERE t0.<Name> IS NOT NULL
            ) AS q
            ORDER BY q.s0 DESC
            """.ReplaceLineEndings("\n"),
            statement.Text);
    }

    [TestMethod]
    public void Write_PagingWithoutAnOrder_StillSorts()
    {
        SqlStatement statement = Write(CreateQuery() with { Limit = 5 });

        Assert.EndsWith("ORDER BY 1\nPAGE 0 5", statement.Text);
        Assert.DoesNotContain("WHERE", statement.Text);
    }

    [TestMethod]
    public void Write_ParametersInEveryPlace_KeepTheOrderOfTheText()
    {
        Comparison inner = new(new ColumnOperand(new ColumnReference("t1", "Name")), ComparisonOperator.Equal, new ValueOperand("inner"));
        Comparison outer = new(new ColumnOperand(Name), ComparisonOperator.Equal, new ValueOperand("outer"));
        RelationalQuery query = CreateQuery(new NoneExist([new TableUse(Store, "t1")], [inner]), outer) with
        {
            Grouping = [0],
            GroupConditions = [new GroupCondition(new RowCountOutput(), ComparisonOperator.Greater, new ValueOperand(5L))],
        };

        SqlStatement statement = Write(query);

        CollectionAssert.AreEqual(new object[] { "inner", "outer", 5L }, statement.Parameters.ToArray());
        Assert.Contains("NOT EXISTS (SELECT 1 FROM <Sales>.<Store> AS t1\nWHERE t1.<Name> = ?)", statement.Text);
        Assert.Contains("GROUP BY q.s0\nHAVING ROWS > ?", statement.Text);
    }

    [TestMethod]
    public void Write_Groups_CalculateOverTheDifferentRows()
    {
        SqlStatement statement = Write(CreateQuery() with
        {
            Projection = [new SlotOutput(0), new AggregateOutput(AggregateFunction.Sum, 0, IsDistinct: true)],
            Grouping = [0],
            Order = [new OutputOrder(new RowCountOutput(), IsDescending: true)],
        });

        Assert.StartsWith("SELECT q.s0, Sum q.s0 True\nFROM (\nSELECT DISTINCT", statement.Text);
        Assert.EndsWith(") AS q\nGROUP BY q.s0\nORDER BY ROWS DESC", statement.Text);
    }

    [TestMethod]
    [DataRow(ComparisonOperator.NotEqual, "<>")]
    [DataRow(ComparisonOperator.LessOrEqual, "<=")]
    [DataRow(ComparisonOperator.Greater, ">")]
    [DataRow(ComparisonOperator.GreaterOrEqual, ">=")]
    public void Write_Operator_IsTheSqlOne(ComparisonOperator comparison, string expected)
    {
        SqlStatement statement = Write(CreateQuery(new Comparison(new ColumnOperand(Name), comparison, new ValueOperand(1L))));

        Assert.Contains($"t0.<Name> {expected} ?", statement.Text);
    }

    // Oracle and Firebird turn a name that is not quoted into capitals, and then find no column of it.
    [TestMethod]
    public void Write_InnerQuery_NamesItsColumnsAsTheyAreRead()
    {
        TableUse inner = new(new TableName(null, "inner"), "t0") { Query = CreateQuery() };
        SelectBlock block = new([inner], [], [new ColumnSlot(new ColumnReference("t0", "c0"))]);

        string sql = Write(new RelationalQuery([block], [new SlotOutput(0)], null, [], false, [], 0, null)).Text;

        Assert.Contains("q.s0 AS <c0>", sql);
        Assert.Contains("t0.<c0> AS s0", sql);
    }

    private static SqlStatement Write(RelationalQuery query) => SqlQueryWriter.Write(query, new PlainDialect());

    private static RelationalQuery CreateQuery(params Condition[] conditions) => new([CreateBlock(conditions)], [new SlotOutput(0)], null, [], false, [], 0, null);

    private static SelectBlock CreateBlock(params Condition[] conditions) => new([new TableUse(Store, "t0")], conditions, [new ColumnSlot(Name)]);

    [TestMethod]
    public void Write_NestedConditions_KeepTheirBracketsAndTheOrderOfTheirValues()
    {
        Operand name = new ColumnOperand(Name);
        TextMatch match = new(TextPlace.Start, new LetterCaseOperand(name, IsUpper: true), new ValueOperand("A"));
        Comparison comparison = new(new JoinedTextOperand([name, new ValueOperand("!")]), ComparisonOperator.Equal, new ValueOperand("B!"));

        SqlStatement statement = Write(CreateQuery(new AnyOf([new Not(match), new AllOf([comparison, new HasValue(Name)])])));

        Assert.EndsWith(
            "WHERE (NOT (Start(UPPER(CAST(t0.<Name> AS TEXT)), CAST(? AS TEXT))) OR ((CAST(t0.<Name> AS TEXT) || CAST(? AS TEXT)) = ? AND t0.<Name> IS NOT NULL))\n) AS q",
            statement.Text);
        CollectionAssert.AreEqual(new object[] { "A", "!", "B!" }, statement.Parameters.ToArray());
    }

    [TestMethod]
    public void Write_SlotsWithoutAColumn_HaveATypeInEveryBlock()
    {
        SelectBlock first = CreateBlock() with { Slots = [new TextSlot(new JoinedTextOperand([new ValueOperand("x")])), new ConstantSlot(3)] };
        SelectBlock second = CreateBlock() with { Slots = [new EmptyTextSlot(), new ConstantSlot(null)] };

        SqlStatement statement = Write(CreateQuery() with { Blocks = [first, second] });

        Assert.Contains("SELECT DISTINCT (CAST(? AS TEXT)) AS s0, 3 AS s1", statement.Text);
        Assert.Contains("SELECT DISTINCT CAST(NULL AS TEXT) AS s0, CASE WHEN 1 = 0 THEN 0 END AS s1", statement.Text);
    }

    [TestMethod]
    public void Write_Arithmetic_TurnsBothSidesIntoItsKindOnce()
    {
        ArithmeticOperand inner = new(new ColumnOperand(Name), ArithmeticOperator.Subtract, new ValueOperand(1L), NumberKind.Whole);
        ArithmeticOperand same = new(inner, ArithmeticOperator.Add, new ValueOperand(2L), NumberKind.Whole);
        ArithmeticOperand outer = new(new ValueOperand(3L), ArithmeticOperator.Divide, same, NumberKind.Exact);

        SqlStatement statement = Write(CreateQuery() with { Blocks = [CreateBlock() with { Slots = [new NumberSlot(outer), new EmptyNumberSlot(NumberKind.Real)] }] });

        Assert.Contains("SELECT DISTINCT (Exact(?) / NULLIF(Exact(((Whole(t0.<Name>) - Whole(?)) + Whole(?))), 0)) AS s0, Real(NULL) AS s1", statement.Text);
        CollectionAssert.AreEqual(new object[] { 3L, 1L, 2L }, statement.Parameters.ToArray());
    }

    [TestMethod]
    public void Write_FunctionsInsideEachOther_WriteEachValueOnceAndInOrder()
    {
        SubstringOperand part = new(new ColumnOperand(Name), new ValueOperand(2L), new ValueOperand(3L));
        RoundedOperand rounded = new(new ArithmeticOperand(new TextLengthOperand(part), ArithmeticOperator.Divide, new ValueOperand(4L), NumberKind.Exact), NumberKind.Exact);

        SqlStatement statement = Write(CreateQuery() with { Blocks = [CreateBlock() with { Slots = [new NumberSlot(rounded), new NumberSlot(new FixedNumberOperand(new ValueOperand(5L), NumberKind.Whole))] }] });

        CollectionAssert.AreEqual(new object[] { 2L, 3L, 4L, 5L }, statement.Parameters.ToArray());
        Assert.Contains("FROM (SELECT CAST(t0.<Name> AS TEXT) AS t, Whole(?) AS b, Whole(?) AS n) AS r)", statement.Text);
        Assert.Contains("Whole(?) AS s1", statement.Text);
    }

    private sealed class PlainDialect : SqlDialect
    {
        public override string WriteNumber(string sql, NumberKind kind) => $"{kind}({sql})";

        public override string WriteDatePart(string date, DatePart part) => $"{part}({date})";

        public override string WriteTextMatch(TextPlace place, Func<string> writeWhole, Func<string> writePart) => $"{place}({writeWhole()}, {writePart()})";

        public override string QuoteIdentifier(string identifier) => $"<{identifier}>";

        public override string WriteRowCount() => "ROWS";

        public override string WriteAggregate(AggregateFunction function, string column, bool isDistinct) => $"{function} {column} {isDistinct}";

        public override string WritePaging(long offset, long? limit) => $"PAGE {offset} {limit}";
    }
}
