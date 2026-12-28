using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.PostgreSql;

[TestClass]
public sealed class RandomQuestionTests : RandomQuestionContractTests
{
    internal static IReadOnlyList<string> TableStatements => Statements;

    protected override IDatabaseSession Open() => new PostgreSqlProvider().Open(TestDatabase.ConnectionInformationForRandomQuestions);
}
