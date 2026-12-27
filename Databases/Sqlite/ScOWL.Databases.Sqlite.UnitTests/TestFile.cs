using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sqlite;

/// <summary>A SQLite file that a test creates and deletes. Without a SQLite library, the test is reported as skipped.</summary>
internal sealed class TestFile : IDisposable
{
    internal TestFile(params string[] statements)
    {
        try
        {
            using SqliteConnection connection = SqliteConnection.Open(Path, isReadOnly: false);
            foreach (string statement in statements)
            {
                _ = connection.Query(statement, [], CancellationToken.None).Count();
            }
        }
        catch (DatabaseException exception) when (exception.InnerException is DllNotFoundException)
        {
            Assert.Inconclusive(exception.Message);
        }
    }

    internal string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"scowl-{Guid.NewGuid():N}.db");

    public void Dispose() => File.Delete(Path);
}
