using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.SqlServer;

[TestClass]
public sealed class RandomQuestionTests : RandomQuestionContractTests
{
    // SQL Server takes far longer to plan a question than to answer it.
    protected override int Questions => 1_000;

    internal static IReadOnlyList<string> TableStatements => Statements;

    protected override IDatabaseSession Open() => new SqlServerProvider().Open(TestDatabase.ConnectionInformationForRandomQuestions);
}
