using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace ScOWL.Nest;

/// <summary>A database server in a container. The data is already in the image, so a copy is ready in seconds.</summary>
/// <param name="repository">Where the Dockerfile is.</param>
/// <param name="storage">Where downloads go.</param>
/// <param name="description">What engine.json says.</param>
public abstract class ContainerEngine(NestRepository repository, NestStorage storage, EngineDescription description) : IDatabaseEngine
{
    /// <summary>The password of the login that can only read. Not a secret: see decision 9.</summary>
    protected const string ReaderPassword = "Nest-Read-1";

    /// <summary>The password of the login that can do everything. Not a secret: see decision 9.</summary>
    protected const string AdminPassword = "Nest-Admin-1";

    private const string Ended = "scowl-nest: the server ended with exit code ";

    // Runs the server until its time is up. One that ends sooner keeps its container a little longer, so that its exit
    // code and log can still be read: --rm removes both. See decision 6.
    private const string Supervise = $"""
        seconds=$1; log=$2; shift 2
        started=$(date +%s)
        timeout --kill-after=20 "$seconds" "$@"
        code=$?
        if [ $(($(date +%s) - started)) -lt "$seconds" ]; then
          [ -z "$log" ] || tail -n 15 "$log"
          echo "{Ended}$code"
          sleep 30
        fi
        exit $code
        """;

    /// <inheritdoc/>
    public virtual int MomentDigits => 6;

    /// <inheritdoc/>
    public virtual bool EmptyIsMissing => false;

    /// <inheritdoc/>
    public abstract string Name { get; }

    /// <summary>Gets the engine's SQL.</summary>
    protected abstract SqlDialect Dialect { get; }

    /// <summary>Gets the port that the server listens on inside the container.</summary>
    protected abstract int Port { get; }

    /// <summary>Gets what engine.json says.</summary>
    protected EngineDescription Description { get; } = description;

    /// <inheritdoc/>
    public string QuoteTable(string table) => Dialect.QuoteTable(table);

    /// <inheritdoc/>
    public string QuoteColumn(string column) => Dialect.QuoteColumn(column);

    /// <inheritdoc/>
    public abstract DbConnection CreateConnection(string connectionString);

    /// <inheritdoc/>
    public abstract CatalogQueries Catalog { get; }

    /// <inheritdoc/>
    public abstract string CatalogType(string type);

    /// <inheritdoc/>
    public async Task<bool> IsPreparedAsync(Dataset dataset) =>
        (await Docker.TryAsync("image", "inspect", "--format", "{{.Id}}", ImageName(dataset)).ConfigureAwait(false)).ExitCode == 0;

    /// <inheritdoc/>
    public async Task PrepareAsync(Dataset dataset)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        string image = ImageName(dataset);
        using IDisposable only = await storage.LockAsync($"build-{Name}-{dataset.Name}", TimeSpan.FromMinutes(30)).ConfigureAwait(false);
        if (!await IsPreparedAsync(dataset).ConfigureAwait(false) && !await PullAsync(dataset).ConfigureAwait(false))
        {
            await BuildAsync(dataset).ConfigureAwait(false);
        }

        await NameAsync(dataset).ConfigureAwait(false);
    }

    /// <summary>Gives a container's name, which says what is in it (decision 23).</summary>
    /// <param name="engine">The engine's name.</param>
    /// <param name="dataset">The dataset's name.</param>
    /// <param name="set">The ID of the set.</param>
    /// <param name="number">Its place in the set.</param>
    /// <returns>The name.</returns>
    public static string ContainerName(string engine, string dataset, string set, int number) => $"scowl-nest-{engine}-{dataset}-{set}-{number}";

    /// <summary>Lists the labels that say what an image holds.</summary>
    /// <param name="engine">The engine's name.</param>
    /// <param name="version">The server's version.</param>
    /// <param name="dataset">The dataset.</param>
    /// <returns>The labels that do not change from one build to another.</returns>
    public static IReadOnlyDictionary<string, string> ImageLabels(string engine, string version, Dataset dataset)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        return new Dictionary<string, string>
        {
            ["scowl-nest.engine"] = engine,
            ["scowl-nest.engine-version"] = version,
            ["scowl-nest.dataset"] = dataset.Name,
            ["scowl-nest.tables"] = dataset.Tables.Count.ToString(CultureInfo.InvariantCulture),
            ["scowl-nest.rows"] = dataset.Tables.Sum(table => table.Rows).ToString(CultureInfo.InvariantCulture),
            ["scowl-nest.licence"] = dataset.Description.Licence,
        };
    }

    // Labels are added on top, so that they are no part of the fingerprint and reach an image that was built or
    // downloaded without them. The tags latest and the version move to the image that was prepared last.
    private async Task NameAsync(Dataset dataset)
    {
        string image = ImageName(dataset);
        string version = Description.Version ?? throw new NestException(NestExitCode.Failed, $"Engines/{Name}/engine.json has no version.", "Add the server's version there.");
        if ((await Docker.RunAsync("image", "inspect", "--format", "{{index .Config.Labels \"scowl-nest.engine\"}}", image).ConfigureAwait(false)).Trim() != Name)
        {
            string folder = Path.GetDirectoryName(storage.PathTo("labels", $"{Name}-{dataset.Name}", "Dockerfile"))!;
            await File.WriteAllTextAsync(Path.Combine(folder, "Dockerfile"), $"FROM {image}\n").ConfigureAwait(false);
            Dictionary<string, string> labels = new(ImageLabels(Name, version, dataset))
            {
                ["org.opencontainers.image.created"] = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                ["org.opencontainers.image.revision"] = await ReadRevisionAsync().ConfigureAwait(false),
            };
            await Docker.RunAsync(["build", "--quiet", .. PlatformArguments, .. labels.SelectMany(label => (string[])["--label", $"{label.Key}={label.Value}"]), "--tag", image, folder]).ConfigureAwait(false);
        }

        string images = image[..image.LastIndexOf(':')];
        await Docker.RunAsync("tag", image, $"{images}:latest").ConfigureAwait(false);
        await Docker.RunAsync("tag", image, $"{images}:{version}").ConfigureAwait(false);
    }

    // The commit of the checkout that the image is named in. Without git, that is not known.
    private async Task<string> ReadRevisionAsync()
    {
        try
        {
            ProcessStartInfo start = new("git", ["-C", repository.Root, "describe", "--always", "--dirty", "--abbrev=12", "--exclude=*"]) { RedirectStandardOutput = true, RedirectStandardError = true };
            using Process git = Process.Start(start)!;
            string commit = await git.StandardOutput.ReadToEndAsync().ConfigureAwait(false);
            await git.WaitForExitAsync().ConfigureAwait(false);
            return git.ExitCode == 0 ? commit.Trim() : "unknown";
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return "unknown";
        }
    }

    private async Task BuildAsync(Dataset dataset)
    {
        string image = ImageName(dataset);

        string context = Path.GetDirectoryName(storage.PathTo("builds", $"{Name}-{dataset.Name}", "Dockerfile"))!;
        foreach (string name in (string[])["Dockerfile", "load.sh"])
        {
            // Docker's shell needs Unix line ends, whatever this checkout has.
            string text = await File.ReadAllTextAsync(Path.Combine(repository.EngineFolder(Name), name)).ConfigureAwait(false);
            text = name == "load.sh" && dataset.Description is { Backup: null, Export: not null } ? AllowCopy(text) : text;
            await File.WriteAllTextAsync(Path.Combine(context, name), text.ReplaceLineEndings("\n")).ConfigureAwait(false);
        }

        string backup = Path.Combine(context, "data.bak");
        string? download = null;
        if (dataset.Description.Backup is { } source)
        {
            string file = await storage.DownloadAsync(source.Url, source.Sha256).ConfigureAwait(false);
            await CopyUnpackedAsync(file, backup).ConfigureAwait(false);
        }
        else if (dataset.Description.Download is { } rows)
        {
            download = await storage.DownloadAsync(rows.Url, rows.Sha256).ConfigureAwait(false);
        }

        List<string> exported = [];
        string script = dataset.Description is { Backup: null, Export: { } export }
            ? WriteLoadScript(dataset, await WriteExportAsync(dataset, export, context, exported).ConfigureAwait(false))
            : WriteLoadScript(dataset, download);
        await File.WriteAllTextAsync(Path.Combine(context, "load.sql"), script).ConfigureAwait(false);
        try
        {
            await Docker.RunAsync(["build", "--quiet", .. PlatformArguments, .. BuildArguments, "--tag", image, context]).ConfigureAwait(false);
        }
        finally
        {
            File.Delete(backup);
            exported.ForEach(File.Delete);
        }
    }

    /// <inheritdoc/>
    public async Task<RunningDatabase> StartAsync(Dataset dataset, string set, int number, TimeSpan lifetime)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        string container = ContainerName(Name, dataset.Name, set, number);
        string seconds = ((int)lifetime.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        await Docker.RunAsync(
        [
            "run", "--detach", "--rm", "--name", container, .. PlatformArguments,
            "--label", $"{Docker.Label}={set}",
            "--label", $"{Docker.MemoryLabel}={Description.MemoryMb}",
            "--memory", $"{Description.MemoryMb}m",
            .. RunArguments,
            "--publish", $"127.0.0.1::{Port}",
            "--entrypoint", "sh",

            // A checkout with Windows line ends would otherwise give the shell a script it cannot read.
            ImageName(dataset), "-c", Supervise.ReplaceLineEndings("\n"), "sh", seconds, LogFile ?? "", .. ServerCommand,
        ]).ConfigureAwait(false);

        string address = (await Docker.RunAsync("port", container, $"{Port}/tcp").ConfigureAwait(false)).Split('\n')[0].Trim();
        return Connect(dataset, container, address[(address.LastIndexOf(':') + 1)..]);
    }

    /// <inheritdoc/>
    public async Task<string?> AskAsync(Dataset dataset, RunningDatabase database, string sql)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentNullException.ThrowIfNull(database);
        CommandOutcome outcome = await Docker.TryAsync(["exec", .. AskArguments(dataset, database.Handle, sql)]).ConfigureAwait(false);
        return outcome.ExitCode == 0 ? outcome.Output.Trim() : null;
    }

    /// <inheritdoc/>
    public async Task<bool> IsThereAsync(RunningDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        return (await Docker.TryAsync("container", "inspect", "--format", "{{.Id}}", database.Handle).ConfigureAwait(false)).ExitCode == 0;
    }

    /// <inheritdoc/>
    public async Task<string?> WhyEndedAsync(RunningDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        CommandOutcome outcome = await Docker.TryAsync("logs", "--tail", "15", database.Handle).ConfigureAwait(false);
        string[] printed = outcome.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (outcome.ExitCode != 0 || printed.LastOrDefault(line => line.StartsWith(Ended, StringComparison.Ordinal)) is not { } end)
        {
            return null;
        }

        // Docker keeps what went to standard error apart, and most servers write their log there.
        IEnumerable<string> lines = printed.Where(line => line != end)
            .Concat(outcome.Error.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).TakeLast(15));
        return $"The server ended with exit code {end[Ended.Length..]}. Its last lines:\n{string.Join('\n', lines)}";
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

    /// <summary>Publishes a prepared image, for computers that would otherwise build it. GitHub's check does this.</summary>
    /// <param name="dataset">The dataset.</param>
    /// <returns>The published name, or null when the engine may not be published.</returns>
    public async Task<string?> PublishAsync(Dataset dataset)
    {
        if (PublishedName(dataset) is not { } shared)
        {
            return null;
        }

        // One tag for each processor. .github/images/merge.sh joins them under the shared name, which is what is pulled.
        string processor = (await Docker.RunAsync("image", "inspect", "--format", "{{.Architecture}}", ImageName(dataset)).ConfigureAwait(false)).Trim();
        string published = $"{shared}-{processor}";

        await Docker.RunAsync("tag", ImageName(dataset), published).ConfigureAwait(false);

        // GitHub refuses pushes for some time after a package is first made, and then takes the same push.
        for (int tries = 1; tries < 6; tries++)
        {
            if ((await Docker.TryAsync("push", "--quiet", published).ConfigureAwait(false)).ExitCode == 0)
            {
                return published;
            }

            await Task.Delay(TimeSpan.FromSeconds(20)).ConfigureAwait(false);
        }

        await Docker.RunAsync("push", "--quiet", published).ConfigureAwait(false);
        return published;
    }

    /// <summary>Gets the arguments that fix the processor type, for a server that exists for one only.</summary>
    protected virtual IReadOnlyList<string> PlatformArguments => [];

    /// <summary>Gets what docker build needs besides what every engine has.</summary>
    protected virtual IReadOnlyList<string> BuildArguments => [];

    /// <summary>Gets what docker run needs besides what every engine has.</summary>
    protected virtual IReadOnlyList<string> RunArguments => [];

    /// <summary>Gets the command that runs the server in the foreground.</summary>
    protected abstract IReadOnlyList<string> ServerCommand { get; }

    /// <summary>Gets the file that the server writes its log to, when it does not print it.</summary>
    protected virtual string? LogFile => null;

    /// <summary>Writes the statement that loads a table from a CSV file of <see cref="RowFiles"/>, while the image is built.</summary>
    /// <param name="table">The table.</param>
    /// <param name="file">The file's path inside the build.</param>
    /// <returns>The statement.</returns>
    protected virtual string WriteCopy(DatasetTable table, string file) =>
        throw new NestException(NestExitCode.Failed, $"{Name} cannot load exported rows yet.", "scowl-nest list");

    /// <summary>Gets the encoding of the CSV that <see cref="WriteCopy"/> loads.</summary>
    protected virtual Encoding ExportEncoding => new UTF8Encoding(false);

    /// <summary>Writes one row of the CSV that <see cref="WriteCopy"/> loads.</summary>
    /// <param name="csv">Where to write.</param>
    /// <param name="table">The table.</param>
    /// <param name="row">The values. Null is a missing value.</param>
    protected virtual void WriteExportRow(TextWriter csv, DatasetTable table, IReadOnlyList<string?> row) => RowFiles.Write(csv, row);

    /// <summary>Changes load.sh for a build that loads exported rows.</summary>
    /// <param name="script">The engine's load.sh.</param>
    /// <returns>The script to run.</returns>
    protected virtual string AllowCopy(string script) => script;

    // The tables first without links, then their rows, then the links, so that the order of the rows does not matter.
    private async Task<IEnumerable<string>> WriteExportAsync(Dataset dataset, DatasetExport export, string context, List<string> written)
    {
        List<string> statements =
        [
            .. dataset.Tables.Where(table => Dialect.HasSchemas && table.Name.Contains('.', StringComparison.Ordinal))
                .Select(table => table.Name.Split('.')[0]).Distinct().Select(schema => $"CREATE SCHEMA {Dialect.QuoteColumn(schema)}"),
            .. dataset.Tables.Select(table => Dialect.WriteCreate(table with { ForeignKeys = null })),
        ];
        using ZipArchive zip = await ZipFile.OpenReadAsync(await storage.DownloadAsync(export.Url, export.Sha256).ConfigureAwait(false)).ConfigureAwait(false);
        for (int number = 0; number < dataset.Tables.Count; number++)
        {
            DatasetTable table = dataset.Tables[number];
            string name = $"table{number}.csv";
            string file = Path.Combine(context, name);
            written.Add(file);
            long count = 0;
            await using (StreamWriter csv = new(file, false, ExportEncoding))
            {
                foreach (IReadOnlyList<string?> row in ExportRows.Read(zip, table, MomentDigits, EmptyIsMissing))
                {
                    WriteExportRow(csv, table, row);
                    count++;
                }
            }

            if (count > 0)
            {
                statements.Add(WriteCopy(table, $"/nest/{name}"));
            }
        }

        statements.AddRange(dataset.Tables.SelectMany(table => (table.ForeignKeys ?? []).Select(link =>
            $"ALTER TABLE {Dialect.QuoteTable(table.Name)} ADD FOREIGN KEY ({string.Join(", ", link.Columns.Select(Dialect.QuoteColumn))}) REFERENCES {Dialect.QuoteTable(link.Table)} ({string.Join(", ", link.References.Select(Dialect.QuoteColumn))})")));
        return statements;
    }

    /// <summary>Writes the SQL that loads a dataset while its image is built.</summary>
    /// <param name="dataset">The dataset.</param>
    /// <param name="statements">What creates and fills the tables. Empty when the data is a backup.</param>
    /// <returns>A script for the engine's own command line.</returns>
    protected abstract string WriteLoadScript(Dataset dataset, IEnumerable<string> statements);

    /// <summary>Describes how to connect to a copy.</summary>
    /// <param name="dataset">The dataset.</param>
    /// <param name="container">The container.</param>
    /// <param name="port">The port on this computer.</param>
    /// <returns>The database.</returns>
    protected abstract RunningDatabase Connect(Dataset dataset, string container, string port);

    /// <summary>Gives the arguments of docker exec that run a query as the reader and print only its value.</summary>
    /// <param name="dataset">The dataset.</param>
    /// <param name="container">The container.</param>
    /// <param name="sql">The query.</param>
    /// <returns>The arguments.</returns>
    protected abstract IReadOnlyList<string> AskArguments(Dataset dataset, string container, string sql);

    /// <summary>Lists what a connection string is made of.</summary>
    /// <param name="dataset">The dataset.</param>
    /// <param name="port">The port on this computer.</param>
    /// <returns>The parts, by name.</returns>
    protected static IReadOnlyDictionary<string, string> ListParts(Dataset dataset, string port)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        return new Dictionary<string, string> { ["host"] = "127.0.0.1", ["port"] = port, ["database"] = dataset.DatabaseName, ["user"] = "reader", ["password"] = ReaderPassword };
    }

    private string WriteLoadScript(Dataset dataset, string? download) =>
        WriteLoadScript(dataset, dataset.Description.Backup is null ? Dialect.WriteStatements(dataset, dataset.ReadRows(download)) : []);

    // A dump of SQL text is often packed with gzip, which the server's command line cannot read.
    private static async Task CopyUnpackedAsync(string source, string target)
    {
        await using FileStream read = File.OpenRead(source);
        await using Stream unpacked = source.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ? new GZipStream(read, CompressionMode.Decompress) : read;
        await using FileStream written = File.Create(target);
        await unpacked.CopyToAsync(written).ConfigureAwait(false);
    }

    // Another processor, no network, or a change that is not published yet: then it is built here.
    // SCOWL_NEST_BUILD=1 builds even what is published, to find out whether it can still be built.
    private async Task<bool> PullAsync(Dataset dataset)
    {
        if (Environment.GetEnvironmentVariable("SCOWL_NEST_BUILD") == "1"
            || PublishedName(dataset) is not { } published || (await Docker.TryAsync("pull", "--quiet", published).ConfigureAwait(false)).ExitCode != 0)
        {
            return false;
        }

        await Docker.RunAsync("tag", published, ImageName(dataset)).ConfigureAwait(false);
        return true;
    }

    // One package with a tag for each database (decision 12).
    /// <summary>Gives the URL that a dataset's image is published under, or null if the engine publishes none.</summary>
    /// <param name="dataset">The dataset, as this engine holds it.</param>
    /// <returns>The URL.</returns>
    public string? PublishedName(Dataset dataset) => Description.Registry is { } registry ? $"{registry}:{ShortName(dataset).Replace(':', '-')}" : null;

    private string ImageName(Dataset dataset) => $"scowl-nest/testdb-{ShortName(dataset)}";

    private string ShortName(Dataset dataset)
    {
        string folder = repository.EngineFolder(Name);
        string print = Fingerprint.Of(dataset, Dialect, File.ReadAllText(Path.Combine(folder, "Dockerfile")), File.ReadAllText(Path.Combine(folder, "load.sh")), WriteLoadScript(dataset, []));
        return $"{Name}-{dataset.Name}:{print}";
    }
}
