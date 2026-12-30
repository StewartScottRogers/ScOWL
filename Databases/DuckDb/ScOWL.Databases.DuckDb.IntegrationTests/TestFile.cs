using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.DuckDb;

/// <summary>A DuckDB file with the results of some statements, deleted afterwards.</summary>
internal sealed class TestFile : IDisposable
{
    internal TestFile(params IReadOnlyList<string> statements)
    {
        using DuckDbConnection connection = Open(isReadOnly: false);
        foreach (string statement in statements)
        {
            _ = connection.Query(statement, [], CancellationToken.None).Count();
        }
    }

    internal string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"scowl_tests_{Guid.NewGuid():N}.duckdb");

    /// <summary>Opens the file. On a computer without DuckDB's library, the test is reported as skipped.</summary>
    internal DuckDbConnection Open(bool isReadOnly = true)
    {
        try
        {
            return DuckDbConnection.Open(Path, isReadOnly);
        }
        catch (DatabaseException exception) when (exception.InnerException is DllNotFoundException)
        {
            Assert.Inconclusive(exception.Message);
            throw;
        }
    }

    public void Dispose() => File.Delete(Path);
}
