using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Firebird;

[TestClass]
public sealed class RandomQuestionTests : RandomQuestionContractTests
{
    protected override bool ConvertsTexts => false;

    // Firebird inserts one row at a time.
    internal static IEnumerable<string> TableStatements => Statements.SelectMany(statement =>
    {
        const string Values = " VALUES ";
        int place = statement.IndexOf(Values, StringComparison.Ordinal) + Values.Length;
        return place < Values.Length ? [statement] : statement[place..].Split("),(").Select(row => $"{statement[..place]}({row.Trim('(', ')')})");
    });

    protected override bool IsTooLarge(DatabaseException exception) => exception.Message.Contains("256 tables", StringComparison.Ordinal);

    protected override IDatabaseSession Open() => new FirebirdProvider().Open(TestDatabase.ConnectionInformationForRandomQuestions);
}
