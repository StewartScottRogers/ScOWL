using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.SqlServer;

[TestClass]
public sealed class AdventureWorksTests : AdventureWorksContractTests
{
    protected override IDatabaseProvider Provider { get; } = new SqlServerProvider();

    protected override string ConnectionInformation => TestDatabase.ConnectionInformation;
}
