using System.Data.Common;
using System.Globalization;
using System.IO.Compression;

namespace ScOWL.Nest;

/// <summary>A database that is a file and runs inside the program that opens it. Every set gets its own copy.</summary>
/// <param name="storage">Where the files are.</param>
public abstract class FileEngine(NestStorage storage) : IDatabaseEngine
{
    /// <inheritdoc/>
    public virtual int MomentDigits => 6;

    /// <inheritdoc/>
    public virtual bool EmptyIsMissing => false;

    /// <inheritdoc/>
    public abstract string Name { get; }

    /// <summary>Gets the engine's SQL.</summary>
    protected abstract SqlDialect Dialect { get; }

    /// <summary>Gets what makes a connection string read only.</summary>
    protected abstract string ReadOnly { get; }

    /// <summary>Gets what keeps a connection from holding its file open after it is closed.</summary>
    protected virtual string Unpooled => string.Empty;

    /// <summary>Makes a connection, not yet open.</summary>
    /// <param name="connectionString">Its connection string.</param>
    /// <returns>The connection.</returns>
    protected abstract DbConnection Connect(string connectionString);

    /// <inheritdoc/>
    public string QuoteTable(string table) => Dialect.QuoteTable(table);

    /// <inheritdoc/>
    public string QuoteColumn(string column) => Dialect.QuoteColumn(column);

    /// <inheritdoc/>
    public DbConnection CreateConnection(string connectionString) => Connect($"{connectionString}{Unpooled}");

    /// <inheritdoc/>
    public abstract CatalogQueries Catalog { get; }

    /// <inheritdoc/>
    public abstract string CatalogType(string type);

    /// <inheritdoc/>
    public Task<bool> IsPreparedAsync(Dataset dataset) => Task.FromResult(File.Exists(PreparedFile(dataset)));

    /// <inheritdoc/>
    public async Task PrepareAsync(Dataset dataset)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        string file = PreparedFile(dataset);
        using IDisposable only = await storage.LockAsync($"{Name}-{dataset.Name}", TimeSpan.FromMinutes(30)).ConfigureAwait(false);
        if (File.Exists(file))
        {
            return;
        }

        string? download = dataset.Description.Download is { } source ? await storage.DownloadAsync(source.Url, source.Sha256).ConfigureAwait(false) : null;
        string partial = $"{file}.partial";
        File.Delete(partial);
        if (dataset.Description is { Backup: null, Export: { } export })
        {
            string zip = await storage.DownloadAsync(export.Url, export.Sha256).ConfigureAwait(false);
            await using DbConnection target = Open(partial);
            await target.OpenAsync().ConfigureAwait(false);
            using ZipArchive rows = await ZipFile.OpenReadAsync(zip).ConfigureAwait(false);
            await LoadExportAsync(target, dataset, rows).ConfigureAwait(false);
        }
        else
            await using (DbConnection connection = Open(partial))
            {
                await connection.OpenAsync().ConfigureAwait(false);
                await using DbTransaction all = await connection.BeginTransactionAsync().ConfigureAwait(false);
                foreach (string statement in Dialect.WriteStatements(dataset, dataset.ReadRows(download)))
                {
                    await using DbCommand command = connection.CreateCommand();
                    command.Transaction = all;
                    command.CommandText = statement;
                    await command.ExecuteNonQueryAsync().ConfigureAwait(false);
                }

                await all.CommitAsync().ConfigureAwait(false);
            }

        File.Move(partial, file);
    }

    /// <summary>Creates and fills the tables of a dataset whose rows are an export.</summary>
    /// <param name="connection">A new, open database.</param>
    /// <param name="dataset">The dataset, with portable types.</param>
    /// <param name="rows">The export.</param>
    /// <returns>A task that ends when everything is loaded.</returns>
    protected abstract Task LoadExportAsync(DbConnection connection, Dataset dataset, ZipArchive rows);

    /// <summary>Runs one statement.</summary>
    /// <param name="connection">An open connection.</param>
    /// <param name="sql">The statement.</param>
    /// <returns>A task that ends when it has run.</returns>
    protected static async Task RunAsync(DbConnection connection, string sql)
    {
        ArgumentNullException.ThrowIfNull(connection);
        await using DbCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 0;
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<RunningDatabase> StartAsync(Dataset dataset, string set, int number, TimeSpan lifetime)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        string file = storage.PathTo("copies", $"{set}-{number}-{dataset.Name}.{Name}");
        File.Copy(PreparedFile(dataset), file);
        return Task.FromResult(new RunningDatabase($"{Name}/{dataset.Name}", file, $"Data Source={file};{ReadOnly}", $"Data Source={file}", new Dictionary<string, string> { ["file"] = file }));
    }

    /// <inheritdoc/>
    public async Task<string?> AskAsync(Dataset dataset, RunningDatabase database, string sql)
    {
        ArgumentNullException.ThrowIfNull(database);
        await using DbConnection connection = Connect($"{database.Connection}{Unpooled}");
        await connection.OpenAsync().ConfigureAwait(false);
        await using DbCommand command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToString(await command.ExecuteScalarAsync().ConfigureAwait(false), CultureInfo.InvariantCulture);
    }

    /// <inheritdoc/>
    public Task<bool> IsThereAsync(RunningDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        return Task.FromResult(File.Exists(database.Handle));
    }

    /// <inheritdoc/>
    public Task<string?> WhyEndedAsync(RunningDatabase database) => Task.FromResult<string?>(null);

    /// <inheritdoc/>
    public Task StopAsync(RunningDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        foreach (string file in (string[])[$"{database.Handle}-wal", $"{database.Handle}-shm", $"{database.Handle}-journal", $"{database.Handle}.wal", database.Handle])
        {
            try
            {
                File.Delete(file);
            }
            catch (IOException)
            {
                throw new NestException(NestExitCode.Failed, $"{file} is still open in a program.", "Close that program's connection. Then run the same command again.");
            }
        }

        return Task.CompletedTask;
    }

    private DbConnection Open(string file) => Connect($"Data Source={file}{Unpooled}");

    private string PreparedFile(Dataset dataset)
    {
        return storage.PathTo("prepared", $"{dataset.Name}-{Fingerprint.Of(dataset, Dialect)}.{Name}");
    }
}
