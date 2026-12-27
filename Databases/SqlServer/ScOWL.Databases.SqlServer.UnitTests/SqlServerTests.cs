using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.SqlServer;

[TestClass]
public sealed class SqlServerTests
{
    private readonly SqlServerDialect _dialect = new();

    [TestMethod]
    public void QuoteIdentifier_ClosingBracket_CannotEndTheName()
    {
        Assert.AreEqual("[a]]; DROP TABLE x --]", _dialect.QuoteIdentifier("a]; DROP TABLE x --"));
    }

    [TestMethod]
    [DataRow(5L, null, "OFFSET 5 ROWS")]
    [DataRow(5L, 10L, "OFFSET 5 ROWS FETCH NEXT 10 ROWS ONLY")]
    [DataRow(0L, 0L, "OFFSET 9223372036854775807 ROWS")]
    public void WritePaging_WritesSqlServersOwnClause(long offset, long? limit, string expected)
    {
        Assert.AreEqual(expected, _dialect.WritePaging(offset, limit));
    }

    [TestMethod]
    [DataRow("driver = {Mine};Server=x", "driver = {Mine};Server=x")]
    [DataRow("Server=x", "Driver={ODBC Driver 18 for SQL Server};Server=x")]
    public void CompleteConnectionString_AddsTheNewestDriverOnlyWhenNoneIsNamed(string information, string expected)
    {
        string[] installed = ["Other", "ODBC Driver 17 for SQL Server", "ODBC Driver 18 for SQL Server"];

        Assert.AreEqual(expected, SqlServerProvider.CompleteConnectionString(information, () => installed));
    }

    [TestMethod]
    public void CompleteConnectionString_NoDriver_SaysWhatToInstall()
    {
        DatabaseException exception = Assert.ThrowsExactly<DatabaseException>(() => SqlServerProvider.CompleteConnectionString("Server=x", () => ["Other"]));

        Assert.Contains("Install Microsoft's ODBC Driver 18 for SQL Server", exception.Message);
    }

    [TestMethod]
    public void Capabilities_AreReadingOnly()
    {
        Assert.AreEqual(DatabaseCapabilities.Read, new SqlServerProvider().Capabilities);
    }
}
