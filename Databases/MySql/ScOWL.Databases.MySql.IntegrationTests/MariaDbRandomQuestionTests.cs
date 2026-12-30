using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.MySql;

[TestClass]
public sealed class MariaDbRandomQuestionTests : RandomQuestionContractTests
{
    protected override IDatabaseSession Open() => new MariaDbProvider().Open(TestDatabase.OnMariaDb.ConnectionInformationForRandomQuestions);
}
