using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.SqlServer;

[TestClass]
public sealed class SqlServerProviderTests : ProviderContractTests
{
    protected override IDatabaseProvider Provider { get; } = new SqlServerProvider();

    protected override string ConnectionInformation => TestDatabase.ConnectionInformation;

    [TestMethod]
    public void Open_WrongDatabase_FailsWithoutRepeatingThePassword()
    {
        DatabaseException exception = Assert.ThrowsExactly<DatabaseException>(
            () => Provider.Open($"{TestDatabase.Server};Database=ScOWL_Missing;APP=hunter2"));

        Assert.DoesNotContain("hunter2", exception.Message);
    }
}
