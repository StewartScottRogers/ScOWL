namespace ScOWL.Nest;

/// <summary>What engine.json says.</summary>
/// <param name="About">What the engine is.</param>
/// <param name="Kind">container, or file for an engine that runs inside the program that uses it.</param>
/// <param name="MemoryMb">The memory one database gets.</param>
/// <param name="Registry">Where built images are published, for an engine whose licence allows it.</param>
/// <param name="Skips">Datasets that this engine cannot hold as they are.</param>
public sealed record EngineDescription(string About, string Kind, int MemoryMb, string? Registry = null, IReadOnlyList<string>? Skips = null)
{
    /// <summary>Tells whether this engine offers a dataset.</summary>
    /// <param name="engine">The engine's name.</param>
    /// <param name="dataset">The dataset.</param>
    /// <returns>True when the database exists.</returns>
    public bool Offers(string engine, Dataset dataset) => dataset is not null && dataset.FitsEngine(engine) && !(Skips?.Contains(dataset.Name) ?? false);
}

/// <summary>A database that is being started or is running.</summary>
/// <param name="Database">What was asked for, such as sqlserver/gaps.</param>
/// <param name="Handle">What the engine finds it by: a container's name or a file's path.</param>
/// <param name="Connection">A connection string that can only read.</param>
/// <param name="AdminConnection">A connection string that can also write.</param>
/// <param name="Parts">What Connection is made of, for a program that wants another form.</param>
public sealed record RunningDatabase(string Database, string Handle, string Connection, string AdminConnection, IReadOnlyDictionary<string, string>? Parts = null);

/// <summary>A kind of database. Add one in Engines/ and in <see cref="NestCommands"/>.</summary>
public interface IDatabaseEngine
{
    /// <summary>Gets the name, which is also its folder in Engines/.</summary>
    string Name { get; }

    /// <summary>Tells whether a dataset is ready to start on this computer.</summary>
    /// <param name="dataset">The dataset.</param>
    /// <returns>True when <see cref="StartAsync"/> can be called.</returns>
    Task<bool> IsPreparedAsync(Dataset dataset);

    /// <summary>Builds what <see cref="StartAsync"/> copies. Does nothing when it is there already.</summary>
    /// <param name="dataset">The dataset.</param>
    /// <returns>A task that ends when it is built.</returns>
    Task PrepareAsync(Dataset dataset);

    /// <summary>Starts a fresh copy, without waiting until it answers.</summary>
    /// <param name="dataset">The dataset.</param>
    /// <param name="set">The ID of the set it belongs to.</param>
    /// <param name="number">Its place in the set.</param>
    /// <param name="lifetime">After this time it stops itself.</param>
    /// <returns>The database.</returns>
    Task<RunningDatabase> StartAsync(Dataset dataset, string set, int number, TimeSpan lifetime);

    /// <summary>Runs a query that returns one value, with the login that can only read.</summary>
    /// <param name="dataset">The dataset.</param>
    /// <param name="database">The running copy.</param>
    /// <param name="sql">The query.</param>
    /// <returns>The value as text, or null when the database does not answer yet.</returns>
    Task<string?> AskAsync(Dataset dataset, RunningDatabase database, string sql);

    /// <summary>Tells whether a copy still exists.</summary>
    /// <param name="database">The copy.</param>
    /// <returns>False once it stopped itself or was stopped.</returns>
    Task<bool> IsThereAsync(RunningDatabase database);

    /// <summary>Stops a copy and removes it. Does nothing when it is gone already.</summary>
    /// <param name="database">The copy.</param>
    /// <returns>A task that ends when it is gone.</returns>
    Task StopAsync(RunningDatabase database);

    /// <summary>Puts a table's name in quotes.</summary>
    /// <param name="table">The name.</param>
    /// <returns>The quoted name.</returns>
    string QuoteTable(string table);
}
