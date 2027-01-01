using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.MySql;

[TestClass]
public sealed class RandomQuestionTests : RandomQuestionContractTests
{
    protected override bool ConvertsTextsToDecimals => false;

    internal static IReadOnlyList<string> TableStatements => Statements;

    protected override IDatabaseSession Open() => new MySqlProvider().Open(TestDatabase.OnMySql.ConnectionInformationForRandomQuestions);
}
