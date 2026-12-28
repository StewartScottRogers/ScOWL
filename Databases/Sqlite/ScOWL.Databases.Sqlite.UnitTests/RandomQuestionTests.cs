using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sqlite;

[TestClass]
public sealed class RandomQuestionTests : RandomQuestionContractTests, IDisposable
{
    private readonly TestFile _file = new([.. Statements]);

    // SQLite answers the fastest, so it gets the most questions. Some mistakes show only once in thousands of them.
    protected override int Questions => 20_000;

    public void Dispose() => _file.Dispose();

    protected override IDatabaseSession Open() => new SqliteProvider().Open(_file.Path);
}
