using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ScOWL.Nest;

/// <summary>SQL Server in a container. The data is already in the image, so a copy is ready in seconds.</summary>
/// <param name="repository">Where the Dockerfile is.</param>
/// <param name="storage">Where downloads go.</param>
/// <param name="description">What engine.json says.</param>
public sealed class SqlServerEngine(NestRepository repository, NestStorage storage, EngineDescription description) : IDatabaseEngine
{
    // Not secrets. The data is public and thrown away, and the port is open to this computer only (decision 9).
    private const string ReaderPassword = "Nest-Read-1";
    private const string AdminPassword = "Nest-Admin-1";

    /// <inheritdoc/>
    public string Name => "sqlserver";

    /// <inheritdoc/>
    public string QuoteTable(string table) => SqlDialect.SqlServer.QuoteTable(table);

    /// <inheritdoc/>
    public async Task<bool> IsPreparedAsync(Dataset dataset) =>
        (await Docker.TryAsync("image", "inspect", "--format", "{{.Id}}", ImageName(dataset)).ConfigureAwait(false)).ExitCode == 0;

    /// <inheritdoc/>
    public async Task PrepareAsync(Dataset dataset)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        string image = ImageName(dataset);
        using IDisposable only = await storage.LockAsync($"build-{dataset.Name}", TimeSpan.FromMinutes(30)).ConfigureAwait(false);
        if (await IsPreparedAsync(dataset).ConfigureAwait(false))
        {
            return;
        }

        string context = Path.GetDirectoryName(storage.PathTo("builds", $"sqlserver-{dataset.Name}", "Dockerfile"))!;
        foreach (string name in (string[])["Dockerfile", "load.sh"])
        {
            File.Copy(Path.Combine(repository.EngineFolder(Name), name), Path.Combine(context, name), overwrite: true);
        }

        await File.WriteAllTextAsync(Path.Combine(context, "load.sql"), WriteLoadScript(dataset)).ConfigureAwait(false);
        string backup = Path.Combine(context, "data.bak");
        if (dataset.Description.Backup is { } source)
        {
            File.Copy(await storage.DownloadAsync(source).ConfigureAwait(false), backup, overwrite: true);
        }

        try
        {
            await Docker.RunAsync("build", "--quiet", "--platform", "linux/amd64", "--tag", image, context).ConfigureAwait(false);
        }
        finally
        {
            File.Delete(backup);
        }
    }

    /// <inheritdoc/>
    public async Task<RunningDatabase> StartAsync(Dataset dataset, string set, int number, TimeSpan lifetime)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        string container = $"scowl-nest-{set}-{number}";
        string seconds = ((int)lifetime.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        await Docker.RunAsync(
            "run", "--detach", "--rm", "--name", container, "--platform", "linux/amd64",
            "--label", $"{Docker.Label}={set}",
            "--label", $"{Docker.MemoryLabel}={description.MemoryMb}",
            "--memory", $"{description.MemoryMb}m",
            "--env", $"MSSQL_MEMORY_LIMIT_MB={description.MemoryMb - 512}",
            "--publish", "127.0.0.1::1433",
            "--entrypoint", "timeout",
            ImageName(dataset), "--kill-after=20", seconds, "/opt/mssql/bin/sqlservr").ConfigureAwait(false);

        string address = (await Docker.RunAsync("port", container, "1433/tcp").ConfigureAwait(false)).Split('\n')[0].Trim();
        string server = $"Server=127.0.0.1,{address[(address.LastIndexOf(':') + 1)..]};Database={dataset.DatabaseName};TrustServerCertificate=yes";
        return new RunningDatabase($"{Name}/{dataset.Name}", container, $"{server};UID=reader;PWD={ReaderPassword}", $"{server};UID=sa;PWD={AdminPassword}");
    }

    /// <inheritdoc/>
    public async Task<string?> AskAsync(Dataset dataset, RunningDatabase database, string sql)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentNullException.ThrowIfNull(database);
        CommandOutcome outcome = await Docker.TryAsync(
            "exec", database.Handle, "/opt/mssql-tools18/bin/sqlcmd", "-C", "-b", "-x", "-I", "-l", "2", "-h", "-1", "-W", "-f", "65001",
            "-S", "localhost", "-U", "reader", "-P", ReaderPassword, "-d", dataset.DatabaseName, "-Q", $"SET NOCOUNT ON; {sql}").ConfigureAwait(false);
        return outcome.ExitCode == 0 ? outcome.Output.Trim() : null;
    }

    /// <inheritdoc/>
    public async Task<bool> IsThereAsync(RunningDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        return (await Docker.TryAsync("container", "inspect", "--format", "{{.Id}}", database.Handle).ConfigureAwait(false)).ExitCode == 0;
    }

    /// <inheritdoc/>
    public async Task StopAsync(RunningDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);

        // Killed, not asked to stop: nothing in it is kept. --rm then removes it.
        await Docker.TryAsync("kill", database.Handle).ConfigureAwait(false);
        for (int tries = 0; tries < 50 && await IsThereAsync(database).ConfigureAwait(false); tries++)
        {
            await Task.Delay(200).ConfigureAwait(false);
        }
    }

    /// <summary>Writes the SQL that loads a dataset while its image is built.</summary>
    /// <param name="dataset">The dataset.</param>
    /// <returns>A script for sqlcmd.</returns>
    public static string WriteLoadScript(Dataset dataset)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        string database = SqlDialect.SqlServer.QuoteTable(dataset.DatabaseName);
        List<string> batches = dataset.Description.Backup is { } backup
            ? [$"RESTORE DATABASE {database} FROM DISK = N'/nest/data.bak' WITH {string.Join(", ", backup.Files.Select(file => $"MOVE N'{file.Key}' TO N'/var/opt/mssql/data/{file.Value}'"))}"]
            : [$"CREATE DATABASE {database}", $"USE {database}", .. SqlDialect.SqlServer.WriteStatements(dataset)];
        batches.AddRange(
        [
            "USE master",
            $"CREATE LOGIN reader WITH PASSWORD = N'{ReaderPassword}', CHECK_POLICY = OFF, DEFAULT_DATABASE = {database}",
            $"USE {database}",
            "CREATE USER reader FOR LOGIN reader",
            "ALTER ROLE db_datareader ADD MEMBER reader",
            "GRANT VIEW DEFINITION TO reader",
        ]);
        return string.Concat(batches.Select(batch => $"{batch}\nGO\n"));
    }

    // The tag is a fingerprint of everything that goes into the image. So a change to the data makes a new image,
    // and an image never holds something other than what the files say.
    private string ImageName(Dataset dataset)
    {
        string folder = repository.EngineFolder(Name);
        string everything = string.Join('\n', File.ReadAllText(Path.Combine(folder, "Dockerfile")), File.ReadAllText(Path.Combine(folder, "load.sh")), WriteLoadScript(dataset), dataset.Description.Backup?.Sha256).Replace("\r", string.Empty, StringComparison.Ordinal);
        return $"scowl-nest/sqlserver-{dataset.Name}:{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(everything)))[..12]}";
    }
}
