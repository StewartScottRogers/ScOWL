using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.MySql;

[TestClass]
public sealed class MySqlDialectTests
{
    private static readonly TableName Shop = new(null, "Shop");
    private static readonly MySqlDialect Dialect = new(new ColumnTypes(
        [new DatabaseColumn(new TableName("town", "shop"), "Number", "int"), new DatabaseColumn(new TableName("town", "shop"), "Name", "varchar(20)")],
        "town"));

    [TestMethod]
    public void Write_Query_QuotesNamesAndSkipsRowsWithoutALimit()
    {
        ColumnReference name = new("t0", "a`b");
        RelationalQuery query = new([new SelectBlock([new TableUse(Shop, "t0")], [], [new ColumnSlot(name)])], [new SlotOutput(0)], null, [], false, [], 3, null);

        string text = SqlQueryWriter.Write(query, Dialect).Text;

        Assert.Contains("t0.`a``b` AS s0\nFROM `Shop` AS t0", text);
        Assert.EndsWith("LIMIT 18446744073709551615 OFFSET 3", text);
    }

    [TestMethod]
    public void WriteSides_TextBesideNumber_ComparesTexts()
    {
        ComparedSide number = new("n", (Shop, "Number"), null);
        ComparedSide name = new("t", (Shop, "Name"), null);

        Assert.AreEqual(("CAST(t AS CHAR)", "CAST(n AS CHAR)"), Dialect.WriteSides(name, ComparisonOperator.Equal, number));
        Assert.AreEqual(("n", "CAST(? AS SIGNED)"), Dialect.WriteSides(number, ComparisonOperator.Equal, new ComparedSide("?", null, "7")));
        Assert.AreEqual(("CAST(n AS CHAR)", "CAST(? AS CHAR)"), Dialect.WriteSides(number, ComparisonOperator.Equal, new ComparedSide("?", null, "07")));
    }
}
