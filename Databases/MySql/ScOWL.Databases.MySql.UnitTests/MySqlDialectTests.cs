using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.MySql;

[TestClass]
public sealed class MySqlDialectTests
{
    private static readonly TableName Shop = new(null, "Shop");
    private static readonly MySqlDialect Dialect = new(new ColumnTypes(
        [new DatabaseColumn(new TableName("town", "shop"), "Number", "int"), new DatabaseColumn(new TableName("town", "shop"), "Name", "varchar(20)"), new DatabaseColumn(new TableName("town", "shop"), "Moment", "timestamp(6)")],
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
    [DataRow("2025-01-02T03:04:05Z", "CAST(LEFT(?, 19) AS DATETIME(6))")]
    [DataRow("2025-01-02T03:04:05.5+02:30", "(CAST(LEFT(?, 21) AS DATETIME(6)) - INTERVAL 150 MINUTE)")]
    [DataRow("2025-01-02T03:04:05-05:00", "(CAST(LEFT(?, 19) AS DATETIME(6)) + INTERVAL 300 MINUTE)")]
    [DataRow("2025-01-02T03:04:05", "?")]
    [DataRow("2025-01-02", "?")]
    public void WriteSides_TimeWithAnOffset_IsMovedToUtc(string text, string expected)
    {
        Assert.AreEqual(expected, Dialect.WriteSides(new ComparedSide("m", (Shop, "Moment"), null), ComparisonOperator.Less, new ComparedSide("?", null, text)).Right);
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

    // The pattern's $ also stands before a form feed or a line separator at the end, which XSD does not trim.
    [TestMethod]
    [DataRow(NumberKind.Whole)]
    [DataRow(NumberKind.Exact)]
    public void WriteIsNumberText_RefusesEverySignThatNoNumberHas(NumberKind kind)
    {
        string sql = Dialect.WriteIsNumberText(() => "t0.c", kind);

        Assert.Contains("NOT REGEXP '[^0-9+.-]'", sql);
    }
}
