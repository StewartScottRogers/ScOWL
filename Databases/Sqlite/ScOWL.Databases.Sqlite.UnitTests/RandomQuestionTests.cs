using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sqlite;

[TestClass]
public sealed class RandomQuestionTests : RandomQuestionContractTests, IDisposable
{
    private readonly TestFile _file = new([.. Statements]);

    public void Dispose() => _file.Dispose();

    protected override IDatabaseSession Open() => new SqliteProvider().Open(_file.Path);
}
