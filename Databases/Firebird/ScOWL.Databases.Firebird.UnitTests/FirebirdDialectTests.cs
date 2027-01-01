using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.Firebird;

[TestClass]
public sealed class FirebirdDialectTests
{
    [TestMethod]
    public void Write_Query_ReadsTextsAsBytesAndPutsNullFirst()
    {
        TableName table = new(null, "t");
        ColumnReference name = new("t0", "a\"b");
        ColumnTypes types = new([new TableColumn(new DatabaseColumn(table, "a\"b", "VARCHAR(10)"), ColumnType.Text, 10)]);
        RelationalQuery query = new(
            [new SelectBlock([new TableUse(table, "t0")], [new Comparison(new ColumnOperand(name), ComparisonOperator.Equal, new ValueOperand("x"))], [new ColumnSlot(name)])],
            [new SlotOutput(0)],
            null,
            [],
            false,
            [new OutputOrder(new SlotOutput(0), false), new OutputOrder(new SlotOutput(0), true)],
            3,
            5);

        string text = SqlQueryWriter.Write(query, new FirebirdDialect(types)).Text;

        Assert.Contains("CAST(CAST(t0.\"a\"\"b\" AS VARCHAR(10) CHARACTER SET UTF8) AS VARCHAR(40) CHARACTER SET OCTETS) AS s0", text);
        Assert.Contains("WHERE t0.\"a\"\"b\" = CAST(? AS VARCHAR(8191) CHARACTER SET UTF8)", text);
        Assert.EndsWith("ORDER BY q.s0 NULLS FIRST, q.s0 DESC NULLS LAST\nOFFSET 3 ROWS FETCH NEXT 5 ROWS ONLY", text);
    }

    // As a BIGINT, Firebird would give it the column's two digits after the point, which do not fit in 64 bits.
    [TestMethod]
    public void WriteSides_WholeNumberBesideADecimalColumn_IsADecimalFloat()
    {
        TableName table = new(null, "t");
        FirebirdDialect dialect = new(new ColumnTypes([new TableColumn(new DatabaseColumn(table, "Price", "DECIMAL(9, 2)"), ColumnType.ExactNumber, 0)]));

        (string _, string right) = dialect.WriteSides(
            new ComparedSide("p", (table, "Price"), null),
            ComparisonOperator.LessOrEqual,
            new ComparedSide("CAST(? AS BIGINT)", null, long.MaxValue));

        Assert.AreEqual("CAST(CAST(? AS BIGINT) AS DECFLOAT(34))", right);
    }
}
