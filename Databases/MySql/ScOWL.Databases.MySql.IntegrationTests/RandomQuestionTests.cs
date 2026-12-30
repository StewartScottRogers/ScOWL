using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.MySql;

[TestClass]
public sealed class RandomQuestionTests : RandomQuestionContractTests
{
    internal static IReadOnlyList<string> TableStatements => Statements;

    protected override IDatabaseSession Open() => new MySqlProvider().Open(TestDatabase.OnMySql.ConnectionInformationForRandomQuestions);
}
