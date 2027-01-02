namespace ScOWL.Nest.UnitTests;

[TestClass]
public sealed class SqlDialectTests
{
    [TestMethod]
    public void NamesAndTextAreQuotedForSqlServer()
    {
        string sql = Write(SqlDialect.SqlServer, "names");

        Assert.Contains("[Say \"What\"]]] nvarchar(100) NOT NULL", sql);
        Assert.Contains("PRIMARY KEY ([Shop], [Number])", sql);
        Assert.Contains("N'Seán O''Hara'", sql);
    }

    [TestMethod]
    public void EachEngineGetsItsOwnTruthAndMissingValues()
    {
        Assert.Contains("(3, 'No Price', NULL, 2, NULL, FALSE)", Write(SqlDialect.Postgres, "gaps"));
        Assert.Contains("(3, 'No Price', NULL, 2, NULL, 0)", Write(SqlDialect.Sqlite, "gaps"));
    }

    [TestMethod]
    public void DownloadedRowsAreReadByColumnNameAndCleaned()
    {
        string file = Path.GetTempFileName();
        File.WriteAllText(file, """{ "t": [ { "B": "", "A": 1 }, { "A": 2, "B": "x " } ] }""");
        DatasetTable table = new("t", 2, [new DatasetColumn("A", "int"), new DatasetColumn("B", "text(5)", true)]);
        Dataset dataset = new("d", "", new DatasetDescription("", "", "", [], Download: new DatasetDownload("", "", CleanText: true)), [table]);

        string sql = string.Join('\n', SqlDialect.Sqlite.WriteStatements(dataset, dataset.ReadRows(file)));

        File.Delete(file);
        Assert.Contains("(1, NULL),\n(2, 'x')", sql);
    }

    [TestMethod]
    public void ASchemaIsQuotedByItself()
    {
        Assert.AreEqual("[Sales].[Customer]", SqlDialect.SqlServer.QuoteTable("Sales.Customer"));
        Assert.AreEqual("\"Order Line\"", SqlDialect.Sqlite.QuoteTable("Order Line"));
    }

    private static string Write(SqlDialect dialect, string name)
    {
        Dataset dataset = NestRepository.Find().ReadDatasets().Single(dataset => dataset.Name == name);
        return string.Join('\n', dialect.WriteStatements(dataset, dataset.ReadRows(null)));
    }
}
