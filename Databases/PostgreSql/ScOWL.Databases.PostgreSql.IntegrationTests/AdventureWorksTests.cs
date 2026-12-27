using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.PostgreSql;

[TestClass]
public sealed class AdventureWorksTests : AdventureWorksContractTests
{
    protected override IDatabaseProvider Provider { get; } = new PostgreSqlProvider();

    protected override string ConnectionInformation => TestDatabase.ConnectionInformation;
}
