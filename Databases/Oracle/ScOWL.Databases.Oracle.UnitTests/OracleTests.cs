using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.Oracle;

[TestClass]
public sealed class OracleTests
{
    private static readonly string[] Installed = ["SQL Server", "Oracle in instantclient_21_9", "Oracle in instantclient_23_26"];

    [TestMethod]
    [DataRow("Host=h;Database=s;Username=u;Password=p", "Driver={Oracle in instantclient_23_26};DBQ=//h:1521/s;UID=u;PWD=p")]
    [DataRow("DBQ=//h/s;UID=u;PWD=p", "Driver={Oracle in instantclient_23_26};DBQ=//h/s;UID=u;PWD=p")]
    [DataRow("driver = {Mine};DBQ=//h/s", "driver = {Mine};DBQ=//h/s")]
    [DataRow("DSN=mine;UID=u", "DSN=mine;UID=u")]
    public void CompleteConnectionString_AddsWhatIsMissing(string information, string expected) =>
        Assert.AreEqual(expected, OracleProvider.CompleteConnectionString(information, () => Installed));

    [TestMethod]
    [DataRow("Host=h;Database=s;Username=u;Password=p;SslMode=require", "tcps")]
    [DataRow("Host=h;Database=s;Username=u;Password='p;DBQ2'", "semicolon")]
    public void CompleteConnectionString_WhatTheDriverCannotTake_IsRefused(string information, string expected) =>
        Assert.Contains(expected, Assert.ThrowsExactly<DatabaseException>(() => OracleProvider.CompleteConnectionString(information, () => Installed)).Message);

    [TestMethod]
    public void CompleteConnectionString_NoDriver_SaysWhatToInstall() =>
        Assert.Contains("Instant Client", Assert.ThrowsExactly<DatabaseException>(() => OracleProvider.CompleteConnectionString("DBQ=x", () => ["SQL Server"])).Message);

    [TestMethod]
    [DataRow(null, ".AL32UTF8")]
    [DataRow("GERMAN_GERMANY.WE8MSWIN1252", "GERMAN_GERMANY.AL32UTF8")]
    public void DriverLanguage_KeepsTheLanguageAndTakesEveryLetter(string? language, string expected) =>
        Assert.AreEqual(expected, DriverLanguage.Complete(language));

    // Oracle names a text once, so that the SQL grows with the number of REPLACEs and does not double with each.
    [TestMethod]
    public void WriteReplacedText_InsideItself_WritesTheTextOnce()
    {
        OracleDialect dialect = new(new ColumnTypes([]), hasLongTexts: false);
        int written = 0;
        Func<string> text = () =>
        {
            written++;
            return "t0.c";
        };
        for (int depth = 0; depth < 18; depth++)
        {
            Func<string> inner = text;
            text = () => dialect.WriteReplacedText(inner, () => "?", () => "?");
        }

        string sql = text();

        Assert.AreEqual(1, written);
        Assert.IsLessThan(18 * 200, sql.Length);
    }

    [TestMethod]
    public void Write_Query_NamesTablesWithoutAsAndPutsNullFirst()
    {
        TableName table = new(null, "t");
        ColumnReference name = new("t0", "a\"b");
        ColumnTypes types = new([new TableColumn(new DatabaseColumn(table, "a\"b", "VARCHAR2(10)"), ColumnType.Text, NeedsNoSchema: true)]);
        RelationalQuery query = new(
            [new SelectBlock([new TableUse(table, "t0")], [new Comparison(new ColumnOperand(name), ComparisonOperator.Equal, new ValueOperand("x"))], [new ColumnSlot(name)])],
            [new SlotOutput(0)],
            null,
            [],
            false,
            [new OutputOrder(new SlotOutput(0), false), new OutputOrder(new SlotOutput(0), true)],
            3,
            5);

        string text = SqlQueryWriter.Write(query, new OracleDialect(types, hasLongTexts: false)).Text;

        Assert.Contains("\"t\" t0", text);
        Assert.Contains("t0.\"a\"\"b\" = ?", text);
        Assert.EndsWith("ORDER BY q.s0 NULLS FIRST, q.s0 DESC NULLS LAST\nOFFSET 3 ROWS FETCH NEXT 5 ROWS ONLY", text);
    }
}
