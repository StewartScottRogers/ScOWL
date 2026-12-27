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

    private static VisibleColumn Column(string schema, string table, string column, bool needsNoSchema) =>
        new(new DatabaseColumn(new TableName(schema, table), column, "integer"), needsNoSchema);
}
