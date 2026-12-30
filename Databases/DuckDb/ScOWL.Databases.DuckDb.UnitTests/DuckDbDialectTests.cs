using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.DuckDb;

[TestClass]
public sealed class DuckDbDialectTests
{
    [TestMethod]
    public void Write_Query_GivesEachValueItsTypeAndPutsNullFirst()
    {
        ColumnReference price = new("t0", "a\"b");
        Condition[] conditions = [new Comparison(new ColumnOperand(price), ComparisonOperator.Less, new ValueOperand(1.50m)), new Comparison(new ColumnOperand(price), ComparisonOperator.Greater, new ValueOperand(7L))];
        RelationalQuery query = new(
            [new SelectBlock([new TableUse(new TableName("s", "t"), "t0")], conditions, [new ColumnSlot(price)])],
            [new SlotOutput(0)],
            null,
            [],
            false,
            [new OutputOrder(new SlotOutput(0), false), new OutputOrder(new SlotOutput(0), true)],
            3,
            5);

        string text = SqlQueryWriter.Write(query, new DuckDbDialect(new ColumnTypes([]))).Text;

        Assert.Contains("WHERE t0.\"a\"\"b\" < CAST($1 AS DECIMAL(3, 2))\n  AND t0.\"a\"\"b\" > CAST($2 AS BIGINT)", text);
        Assert.EndsWith("ORDER BY q.s0 NULLS FIRST, q.s0 DESC NULLS LAST\nLIMIT 5 OFFSET 3", text);
    }
}
