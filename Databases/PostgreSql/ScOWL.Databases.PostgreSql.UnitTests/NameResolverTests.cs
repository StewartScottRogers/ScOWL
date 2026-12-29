using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.PostgreSql;

[TestClass]
public sealed class NameResolverTests
{
    private readonly NameResolver _resolver = new(
    [
        Column("sales", "customer", "customerid", false),
        Column("public", "Thing", "Id", true),
        Column("public", "thing", "id", true),
        Column("public", "store", "Name", true),
        Column("public", "store", "name", true),
        Column("public", "store", "size", true),
        Column("hidden", "secret", "id", false),
    ]);

    [TestMethod]
    [DataRow("Sales", "Customer", "sales", "customer")]
    [DataRow(null, "STORE", null, "store")]
    [DataRow(null, "Thing", null, "Thing")]
    [DataRow(null, "thing", null, "thing")]
    [DataRow(null, "THING", null, "THING")]
    [DataRow(null, "Secret", null, "Secret")]
    [DataRow("Sales", "Missing", "Sales", "Missing")]
    public void Resolve_Table_TakesTheOnlyOneThatFits(string? schema, string name, string? expectedSchema, string expectedName)
    {
        Assert.AreEqual(new TableName(expectedSchema, expectedName), _resolver.Resolve(new TableName(schema, name)));
    }

    [TestMethod]
    public void Resolve_Query_ReachesEveryNameInIt()
    {
        TableName customer = new("Sales", "Customer");
        ColumnReference outer = new("t0", "SIZE");
        ColumnReference inner = new("t0", "CustomerID");
        NoneExist none = new([new TableUse(customer, "t0")], [new HasValue(inner), new Comparison(new ColumnOperand(inner), ComparisonOperator.Equal, new ValueOperand(1L))]);
        SelectBlock block = new([new TableUse(new TableName(null, "Store"), "t0")], [none, new HasValue(new ColumnReference("t0", "NAME"))], [new ColumnSlot(outer), new EmptySlot(customer, "CUSTOMERID"), new ConstantSlot(1)]);

        SelectBlock resolved = _resolver.Resolve(new RelationalQuery([block], [new SlotOutput(0)], null, [], false, [], 0, null)).Blocks[0];

        TableName realCustomer = new("sales", "customer");
        ColumnReference realInner = new("t0", "customerid");
        Assert.AreEqual(new TableName(null, "store"), resolved.Tables[0].Table);
        CollectionAssert.AreEqual(new Slot[] { new ColumnSlot(new ColumnReference("t0", "size")), new EmptySlot(realCustomer, "customerid"), new ConstantSlot(1) }, resolved.Slots.ToArray());
        NoneExist realNone = (NoneExist)resolved.Conditions[0];
        Assert.AreEqual(realCustomer, realNone.Tables[0].Table);
        CollectionAssert.AreEqual(new Condition[] { new HasValue(realInner), new Comparison(new ColumnOperand(realInner), ComparisonOperator.Equal, new ValueOperand(1L)) }, realNone.Conditions.ToArray());

        // Two columns differ from NAME only in capitals, so it stays, and PostgreSQL says that it is not there.
        Assert.AreEqual(new HasValue(new ColumnReference("t0", "NAME")), resolved.Conditions[1]);
    }

    [TestMethod]
    public void Resolve_NestedParts_ReachesEveryNameInThem()
    {
        RelationalQuery wanted = CreateNested("CustomerID", "Customer");

        SelectBlock resolved = _resolver.Resolve(wanted).Blocks[0];

        SelectBlock expected = CreateNested("customerid", "customer").Blocks[0];
        Assert.AreEqual(Describe(expected), Describe(resolved));
        Assert.DoesNotContain("CustomerID", Describe(resolved));
    }

    private static RelationalQuery CreateNested(string column, string table)
    {
        Operand operand = new ColumnOperand(new ColumnReference("t0", column));
        TextMatch match = new(TextPlace.Start, new LetterCaseOperand(operand, IsUpper: true), new JoinedTextOperand([new ValueOperand("x"), operand]));
        Condition nested = new AnyOf([new Not(match), new AllOf([match, new Comparison(operand, ComparisonOperator.Equal, new ValueOperand(1L))])]);
        SelectBlock block = new([new TableUse(new TableName("sales", table), "t0")], [nested], [new TextSlot(new JoinedTextOperand([operand])), new EmptyTextSlot(), new NumberSlot(new ArithmeticOperand(operand, ArithmeticOperator.Add, operand, NumberKind.Whole)), .. CreateFunctions(operand), new EmptyNumberSlot(NumberKind.Real)]);
        return new RelationalQuery([block], [new SlotOutput(0)], null, [], false, [], 0, null);
    }

    private static Slot[] CreateFunctions(Operand operand) =>
    [
        new TextSlot(new SubstringOperand(operand, operand, operand)),
        new TextSlot(new SubstringOperand(operand, operand, null)),
        new NumberSlot(new TextLengthOperand(operand)),
        new NumberSlot(new AbsoluteOperand(operand, NumberKind.Whole)),
        new NumberSlot(new RoundedOperand(operand, NumberKind.Exact)),
        new NumberSlot(new DatePartOperand(operand, DatePart.Year)),
        new NumberSlot(new FixedNumberOperand(new ValueOperand(1L), NumberKind.Whole)),
    ];

    // Records compare their lists by reference, so compare what is written instead.
    private static string Describe(object? part) => part switch
    {
        SelectBlock block => $"{Describe(block.Tables)} {Describe(block.Conditions)} {Describe(block.Slots)}",
        AnyOf any => $"any{Describe(any.Conditions)}",
        AllOf all => $"all{Describe(all.Conditions)}",
        Not not => $"not({Describe(not.Condition)})",
        TextMatch match => $"{match.Place}({Describe(match.Whole)}, {Describe(match.Part)})",
        LetterCaseOperand letters => $"{letters.IsUpper}({Describe(letters.Text)})",
        JoinedTextOperand joined => $"joined{Describe(joined.Parts)}",
        TextSlot slot => Describe(slot.Text),
        System.Collections.IEnumerable parts and not string => $"[{string.Join(", ", parts.Cast<object>().Select(Describe))}]",
        _ => $"{part}",
    };

    private static VisibleColumn Column(string schema, string table, string column, bool needsNoSchema) =>
        new(new DatabaseColumn(new TableName(schema, table), column, "integer"), needsNoSchema);
}
