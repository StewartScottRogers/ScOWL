using ScOWL.Api;

namespace ScOWL.Wisdom.Contracts;

/// <summary>A database that is ready to be asked: a file from a package, or a container that lives as long as its tests.</summary>
internal sealed class Database(string connection, Func<ValueTask> stop) : IAsyncDisposable
{
    public string Connection => connection;

    public ValueTask DisposeAsync() => stop();

    public static async Task<Database> OpenAsync(Pair pair)
    {
        await SkipUnlessScOWLKnowsAsync(pair);
        if (!pair.IsFile)
        {
            return await Container.StartAsync(pair);
        }

        string file = Path.Combine(AppContext.BaseDirectory, "nest-databases", $"{pair.Ontology}.{pair.Engine}");
        Assert.IsTrue(File.Exists(file), $"The package did not bring {file}.");
        return new Database(file, () => ValueTask.CompletedTask);
    }

    /// <summary>The published package of ScOWL can be behind ScOWL itself. Asked first, so that no container starts for nothing.</summary>
    private static async Task SkipUnlessScOWLKnowsAsync(Pair pair)
    {
        ScOWLResult result = await ScOWLClients.CreateDefault().RunAsync(
            ["check", "--ontology", Path.Combine(pair.Folder, "ontology"), "--database", pair.ScOWLName, "--connection", "none"]);
        if (result.StandardError.Contains("unknown database", StringComparison.Ordinal))
        {
            Assert.Inconclusive($"The published ScOWL package does not know this database yet. {result.StandardError.Trim()}");
        }
    }
}
