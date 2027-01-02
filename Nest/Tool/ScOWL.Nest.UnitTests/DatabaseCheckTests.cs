using System.Data.Common;

namespace ScOWL.Nest.UnitTests;

/// <summary>A check that never fails proves nothing, so these damage a copy and expect to hear of it.</summary>
[TestClass]
public sealed class DatabaseCheckTests
{
    private readonly NestStorage _storage = new(Directory.CreateTempSubdirectory("scowl-nest-test-").FullName);

    [TestCleanup]
    public void RemoveStorage() => Directory.Delete(_storage.Root, recursive: true);

    [TestMethod]
    [DataRow("sqlite", "UPDATE \"author\" SET \"name\" = 'Ada Finc' WHERE \"id\" = 1", "Values in author")]
    [DataRow("duckdb", "UPDATE \"author\" SET \"name\" = 'Ada Finc' WHERE \"id\" = 1", "Values in author")]
    [DataRow("sqlite", "UPDATE \"book\" SET \"subtitle\" = '' WHERE \"subtitle\" IS NULL", "Values in book")]
    [DataRow("sqlite", "UPDATE \"book\" SET \"price\" = \"price\" + 0.01", "Values in book")]
    [DataRow("sqlite", "CREATE TABLE \"more\" (\"id\" INTEGER)", "a table more")]
    [DataRow("sqlite", "ALTER TABLE \"loan\" RENAME COLUMN \"lent_at\" TO \"lent\"", "Columns of loan")]
    [DataRow("duckdb", "ALTER TABLE \"loan\" RENAME COLUMN \"lent_at\" TO \"lent\"", "Columns of loan")]
    public async Task DamageIsFound(string name, string damage, string expected)
    {
        (FileEngine engine, Dataset gaps) = await PrepareAsync(name);
        RunningDatabase database = await engine.StartAsync(gaps, "test", 1, TimeSpan.FromMinutes(1));
        try
        {
            await using (DbConnection admin = engine.CreateConnection(database.AdminConnection))
            {
                await admin.OpenAsync();
                await using DbCommand command = admin.CreateCommand();
                command.CommandText = damage;
                await command.ExecuteNonQueryAsync();
            }

            string wrong = string.Join('\n', await new DatabaseCheck(engine, gaps, database, _storage).RunAsync());

            Assert.Contains(expected, wrong);
        }
        finally
        {
            await engine.StopAsync(database);
        }
    }

    [TestMethod]
    public async Task AReaderThatCanWriteIsFound()
    {
        (FileEngine engine, Dataset gaps) = await PrepareAsync("sqlite");
        RunningDatabase database = await engine.StartAsync(gaps, "test", 1, TimeSpan.FromMinutes(1));
        try
        {
            RunningDatabase open = database with { Connection = database.AdminConnection };

            string wrong = string.Join('\n', await new DatabaseCheck(engine, gaps, open, _storage).RunAsync());

            Assert.Contains("can only read ran", wrong);
        }
        finally
        {
            await engine.StopAsync(database);
        }
    }

    private async Task<(FileEngine Engine, Dataset Dataset)> PrepareAsync(string name)
    {
        FileEngine engine = name == "sqlite" ? new SqliteEngine(_storage) : new DuckDbEngine(_storage);
        Dataset gaps = NestRepository.Find().ReadDatasets().Single(dataset => dataset.Name == "gaps");
        await engine.PrepareAsync(gaps);
        return (engine, gaps);
    }
}
