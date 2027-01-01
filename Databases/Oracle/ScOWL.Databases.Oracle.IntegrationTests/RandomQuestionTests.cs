using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Oracle;

[TestClass]
public sealed class RandomQuestionTests : RandomQuestionContractTests
{
    protected override bool ConvertsTexts => false;

    // SIZE is a word of Oracle's own, and a table without quotes gets its name in capitals.
    internal static IEnumerable<string> TableStatements => Statements.Select(statement => statement.Replace(" Size INTEGER", " \"SIZE\" INTEGER", StringComparison.Ordinal));

    protected override bool IsTooLarge(DatabaseException exception) => exception.Message.Contains("too large for Oracle's ODBC driver", StringComparison.Ordinal);

    protected override IDatabaseSession Open() => new OracleProvider().Open(TestDatabase.ConnectionInformationForRandomQuestions);
}
