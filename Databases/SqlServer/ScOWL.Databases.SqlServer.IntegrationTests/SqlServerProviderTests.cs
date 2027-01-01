using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.SqlServer;

[TestClass]
public sealed class SqlServerProviderTests : ProviderContractTests
{
    protected override IDatabaseProvider Provider { get; } = new SqlServerProvider();

    protected override string ConnectionInformation => TestDatabase.ConnectionInformation;

    [TestMethod]
    public void Run_NameWithADot_TakesTheTableOfThatSchemaWhenBothAreThere() => Assert.AreEqual("schema", ReadPersonAddress());

    [TestMethod]
    public void Open_WrongDatabase_FailsWithoutRepeatingThePassword()
    {
        DatabaseException exception = Assert.ThrowsExactly<DatabaseException>(
            () => Provider.Open($"{TestDatabase.Server};Database=ScOWL_Missing;APP=hunter2"));

        Assert.DoesNotContain("hunter2", exception.Message);
    }

    // SQL Server writes the letters of a GUID as capitals.
    [TestMethod]
    [DataRow(null, "Marked", "Mark", "6F9619FF-8B86-D011-B42D-00C04FC964FF", 1)]
    [DataRow(null, "Marked", "Mark", "6f9619ff-8b86-d011-b42d-00c04fc964ff", 0)]
    [DataRow(null, "Marked", "Mark", "abc", 0)]
    [DataRow(null, "ScOWL Thing", "Day", "2025-01-02", 1)]
    [DataRow(null, "ScOWL Thing", "Day", "abc", 0)]
    [DataRow(null, "ScOWL Thing", "At", "2025-01-02T03:04:05", 1)]
    [DataRow(null, "ScOWL Thing", "At", "abc", 0)]
    [DataRow(null, "ScOWL Thing", "IsOpen", "true", 1)]
    [DataRow(null, "ScOWL Thing", "IsOpen", "abc", 0)]
    [DataRow(null, "Renamed", "Name", "dbo", 1)]
    [DataRow(null, "Renamed", "Name", "DBO", 0)]
    [DataRow("sys", "schemas", "schema_id", "1", 1)]
    [DataRow("sys", "schemas", "schema_id", "01", 0)]
    [DataRow("sys", "schemas", "schema_id", "abc", 0)]
    public void Run_KeyFromAnIri_IsOnlyTheKeyThatSqlServerWritesSo(string? schema, string table, string column, string key, int expected)
    {
        ColumnReference compared = new("t0", column);
        Comparison isKey = new(new ColumnOperand(compared), ComparisonOperator.Equal, new ValueOperand(key), AreKeys: true);
        SelectBlock block = new([new TableUse(new TableName(schema, table), "t0")], [isKey], [new ColumnSlot(compared)]);
        using IDatabaseSession session = Provider.Open(ConnectionInformation);

        Assert.HasCount(expected, session.Run(new RelationalQuery([block], [new SlotOutput(0)], null, [], false, [], 0, null), CancellationToken.None));
    }
}
