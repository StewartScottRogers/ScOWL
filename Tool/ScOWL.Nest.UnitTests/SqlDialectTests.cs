namespace ScOWL.Nest.UnitTests;

[TestClass]
public sealed class SqlDialectTests
{
    [TestMethod]
    public void NamesAndTextAreQuotedForSqlServer()
    {
        string sql = string.Join('\n', SqlDialect.SqlServer.WriteStatements(NestRepository.Find().ReadDatasets().Single(dataset => dataset.Name == "names")));

        Assert.Contains("[Say \"What\"]]] nvarchar(100) NOT NULL", sql);
        Assert.Contains("PRIMARY KEY ([Shop], [Number])", sql);
        Assert.Contains("N'Seán O''Hara'", sql);
    }

    [TestMethod]
    public void ASchemaIsQuotedByItself()
    {
        Assert.AreEqual("[Sales].[Customer]", SqlDialect.SqlServer.QuoteTable("Sales.Customer"));
        Assert.AreEqual("\"Order Line\"", SqlDialect.Sqlite.QuoteTable("Order Line"));
    }
}
