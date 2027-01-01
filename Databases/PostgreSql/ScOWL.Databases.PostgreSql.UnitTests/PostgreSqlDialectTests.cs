using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.PostgreSql;

[TestClass]
public sealed class PostgreSqlDialectTests
{
    [TestMethod]
    public void Write_Query_NumbersItsValuesAndPutsNullFirst()
    {
        ColumnReference name = new("t0", "a\"b?");
        Condition[] conditions = [new Comparison(new ColumnOperand(name), ComparisonOperator.Equal, new ValueOperand("x")), new Comparison(new ColumnOperand(name), ComparisonOperator.Less, new ValueOperand(1.5m))];
        RelationalQuery query = new(
            [new SelectBlock([new TableUse(new TableName("s", "t"), "t0")], conditions, [new ColumnSlot(name)])],
            [new SlotOutput(0)],
            null,
            [],
            false,
            [new OutputOrder(new SlotOutput(0), false), new OutputOrder(new SlotOutput(0), true)],
            3,
            5);

        string text = SqlQueryWriter.Write(query, new PostgreSqlDialect(new ColumnTypes([]))).Text;

        Assert.Contains("WHERE t0.\"a\"\"b?\" = $1\n  AND t0.\"a\"\"b?\" < $2::numeric", text);
        Assert.EndsWith("ORDER BY q.s0 NULLS FIRST, q.s0 DESC NULLS LAST\nLIMIT 5 OFFSET 3", text);
    }

    // PostgreSQL stops at two texts that name different collations.
    [TestMethod]
    public void WriteReplacedText_GivesEveryTextTheSameCollation()
    {
        string sql = new PostgreSqlDialect(new ColumnTypes([])).WriteReplacedText(() => "a", () => "b", () => "c");

        Assert.AreEqual("replace(a COLLATE \"C\", b COLLATE \"C\", c COLLATE \"C\") COLLATE \"default\"", sql);
    }
}
