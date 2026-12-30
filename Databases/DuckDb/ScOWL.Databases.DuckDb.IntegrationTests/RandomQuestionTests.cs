using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.DuckDb;

[TestClass]
public sealed class RandomQuestionTests : RandomQuestionContractTests, IDisposable
{
    private TestFile? _file;

    public void Dispose() => _file?.Dispose();

    protected override IDatabaseSession Open()
    {
        _file = new TestFile(Statements);
        return new DuckDbProvider().Open(_file.Path);
    }
}
