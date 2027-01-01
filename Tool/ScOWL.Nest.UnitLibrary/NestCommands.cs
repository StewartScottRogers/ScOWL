using System.Globalization;
using System.Security.Cryptography;

namespace ScOWL.Nest;

/// <summary>The commands of scowl-nest. AGENTS.md describes them; change both together.</summary>
public sealed class NestCommands
{
    // Room that stays free for everything else on the computer.
    private const int SpareDiskMb = 2048;

    private const string Usage = "scowl-nest list | describe <database> [table] | prepare <database>... | up <database>... [--minutes 60] | status | down <id> | verify <database>";
    private const int LongestMinutes = 24 * 60;
    private static readonly TimeSpan LongestStart = TimeSpan.FromSeconds(90);

    private readonly TextWriter _output;
    private readonly TextWriter _error;
    private readonly NestStorage _storage;
    private readonly Func<long?> _freeDiskMb;
    private readonly IReadOnlyList<Dataset> _datasets;
    private readonly Dictionary<string, (IDatabaseEngine Engine, EngineDescription Description)> _engines;

    /// <summary>Initializes a new instance of the <see cref="NestCommands"/> class.</summary>
    /// <param name="repository">The checkout with the datasets and engines.</param>
    /// <param name="output">Where results go.</param>
    /// <param name="error">Where errors go.</param>
    /// <param name="storage">Where files are kept. The usual folder when not given.</param>
    /// <param name="freeDiskMb">Gives the free disk, or null when it is not to be checked. Asks the drive when not given.</param>
    public NestCommands(NestRepository repository, TextWriter output, TextWriter error, NestStorage? storage = null, Func<long?>? freeDiskMb = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        _output = output;
        _error = error;
        _storage = storage ?? NestStorage.Find();
        _freeDiskMb = freeDiskMb ?? (() => FreeDiskMb(_storage));
        _datasets = repository.ReadDatasets();

        EngineDescription Describe(string name)
        {
            string file = Path.Combine(repository.EngineFolder(name), "engine.json");
            return NestJson.Read<EngineDescription>(File.ReadAllText(file), file);
        }

        // One entry for each engine.
        IDatabaseEngine[] engines =
        [
            new SqliteEngine(_storage),
            new DuckDbEngine(_storage),
            new PostgresEngine(repository, _storage, Describe("postgres")),
            new SqlServerEngine(repository, _storage, Describe("sqlserver")),
            new MariaDbEngine(repository, _storage, Describe("mariadb")),
            new MySqlEngine(repository, _storage, Describe("mysql")),
            new FirebirdEngine(repository, _storage, Describe("firebird")),
            new OracleEngine(repository, _storage, Describe("oracle")),
        ];
        _engines = engines.ToDictionary(engine => engine.Name, engine => (engine, Describe(engine.Name)));
    }

    /// <summary>Runs one command.</summary>
    /// <param name="arguments">The command line.</param>
    /// <returns>The exit code.</returns>
    public async Task<int> RunAsync(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        try
        {
            object result = arguments switch
            {
                ["list"] => await ListAsync().ConfigureAwait(false),
                ["describe", string database] => await DescribeAsync(database).ConfigureAwait(false),
                ["describe", string database, string table] => DescribeTable(database, table),
                ["prepare", _, ..] => await PrepareAsync([.. arguments.Skip(1)]).ConfigureAwait(false),
                ["up", _, ..] => await UpAsync([.. arguments.Skip(1)]).ConfigureAwait(false),
                ["status"] => await StatusAsync().ConfigureAwait(false),
                ["down", string id] => await DownAsync(id).ConfigureAwait(false),
                ["publish"] => await PublishAsync().ConfigureAwait(false),
                ["export", string database, string file] => await ExportAsync(database, file).ConfigureAwait(false),
                ["record", string database] => await RecordAsync(database).ConfigureAwait(false),
                ["verify", string database] => await VerifyAsync(database).ConfigureAwait(false),
                _ => throw new NestException(NestExitCode.NotUnderstood, "The command line was not understood.", Usage),
            };
            await _output.WriteLineAsync(NestJson.Write(result)).ConfigureAwait(false);
            return (int)NestExitCode.Done;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return await ReportAsync(exception, _error).ConfigureAwait(false);
        }
    }

    /// <summary>Makes the commands and runs one command line. A checkout that cannot be read is an error like any other.</summary>
    /// <param name="repository">Finds the checkout with the datasets and engines.</param>
    /// <param name="arguments">The command line.</param>
    /// <param name="output">Where results go.</param>
    /// <param name="error">Where errors go.</param>
    /// <param name="rebuild">What to do next when the program is older than its source. Null when it is not.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> StartAsync(Func<NestRepository> repository, IReadOnlyList<string> arguments, TextWriter output, TextWriter error, string? rebuild = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        NestCommands commands;
        try
        {
            commands = new NestCommands(repository(), output, error);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // An older program often cannot read newer files, so building it comes before correcting them.
            return await ReportAsync(exception, error, rebuild).ConfigureAwait(false);
        }

        if (rebuild is not null)
        {
            await error.WriteLineAsync($"Warning: this program is older than its source. {rebuild}").ConfigureAwait(false);
        }

        return await commands.RunAsync(arguments).ConfigureAwait(false);
    }

    private static async Task<int> ReportAsync(Exception exception, TextWriter error, string? next = null)
    {
        // An agent reads JSON here as well, never a bare stack trace.
        NestException? known = exception as NestException;
        object report = known is not null
            ? new { error = known.Message, next = next ?? known.Next }
            : new { error = $"{exception.GetType().Name}: {exception.Message}", next = next ?? "Try once more. If it fails again, this is a fault in scowl-nest.", details = exception.StackTrace };
        await error.WriteLineAsync(NestJson.Write(report)).ConfigureAwait(false);
        return (int)(known?.ExitCode ?? NestExitCode.Failed);
    }

    private async Task<object> ListAsync()
    {
        List<object> databases = [];
        string? note = null;
        foreach (Dataset dataset in _datasets)
        {
            foreach ((IDatabaseEngine engine, EngineDescription description) in _engines.Values.Where(entry => entry.Description.Offers(entry.Engine.Name, dataset)))
            {
                bool? isPrepared = null;
                try
                {
                    isPrepared = await engine.IsPreparedAsync(dataset.For(engine.Name)).ConfigureAwait(false);
                }
                catch (NestException exception) when (exception.ExitCode == NestExitCode.NoDocker)
                {
                    note = $"{exception.Message} {exception.Next}";
                }

                databases.Add(new
                {
                    database = $"{engine.Name}/{dataset.Name}",
                    prepared = isPrepared,
                    memoryMb = description.MemoryMb,
                    diskMb = description.DiskFor(dataset.Name),
                    tables = dataset.Tables.Count,
                    rows = dataset.Tables.Sum(table => table.Rows),
                    about = dataset.Description.About,
                });
            }
        }

        return new { databases, note };
    }

    private async Task<object> DescribeAsync(string name)
    {
        (IDatabaseEngine engine, Dataset dataset) = FindDatabase(name);
        bool? isPrepared = null;
        try
        {
            isPrepared = await engine.IsPreparedAsync(dataset).ConfigureAwait(false);
        }
        catch (NestException exception) when (exception.ExitCode == NestExitCode.NoDocker)
        {
            // The description does not need Docker.
        }

        return new
        {
            database = name,
            prepared = isPrepared,
            diskMb = _engines[engine.Name].Description.DiskFor(dataset.Name),
            dataset.Description.About,
            goodFor = dataset.Description.Tests,
            dataset.Description.Licence,
            tables = dataset.Tables.ToDictionary(table => table.Name, table => table.Rows),
            differs = dataset.Description.Differences?.GetValueOrDefault(engine.Name),
            knownAnswers = dataset.Description.Facts,
            next = $"scowl-nest describe {name} <table>",
        };
    }

    private object DescribeTable(string name, string table)
    {
        Dataset dataset = FindDatabase(name).Dataset;
        return dataset.Tables.FirstOrDefault(candidate => candidate.Name.Equals(table, StringComparison.OrdinalIgnoreCase))
            ?? throw new NestException(NestExitCode.Failed, $"{name} has no table {table}.", $"scowl-nest describe {name}");
    }

    private async Task<object> PrepareAsync(IReadOnlyList<string> names)
    {
        foreach ((IDatabaseEngine engine, Dataset dataset) in names.Distinct().Select(FindDatabase).ToList())
        {
            if (!await engine.IsPreparedAsync(dataset).ConfigureAwait(false))
            {
                CheckDisk(engine.Name, dataset.Name);
            }

            await engine.PrepareAsync(dataset).ConfigureAwait(false);
        }

        return new { prepared = names.Distinct(), next = $"scowl-nest up {string.Join(' ', names)}" };
    }

    // Asked again before each database, because the one before it took its room.
    private void CheckDisk(string engine, string dataset)
    {
        int needed = _engines[engine].Description.DiskFor(dataset);
        if (_freeDiskMb() is { } free && free < needed + SpareDiskMb)
        {
            throw new NestException(
                NestExitCode.NoDiskLeft,
                $"Preparing {engine}/{dataset} needs up to {needed} MB of disk and {SpareDiskMb} MB to spare, and {free} MB are free.",
                "Free some disk space, and do not delete what is not yours. SCOWL_NEST_DISK_CHECK=0 switches this check off.");
        }
    }

    // The drive with our own folder, which is also where Docker Desktop keeps its images unless it was moved.
    private static long? FreeDiskMb(NestStorage storage)
    {
        // GitHub's runners are thrown away after each job, and hold large images with less room to spare than this asks.
        if (Environment.GetEnvironmentVariable("SCOWL_NEST_DISK_CHECK") == "0" || Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
        {
            return null;
        }

        string folder = Directory.CreateDirectory(storage.Root).FullName;
        try
        {
            return new DriveInfo(OperatingSystem.IsWindows() ? Path.GetPathRoot(folder)! : folder).AvailableFreeSpace / (1024 * 1024);
        }
        catch (Exception exception) when (exception is ArgumentException or IOException)
        {
            return null; // A network folder has no drive to ask.
        }
    }

    // Not in the usage text: only this repository's check on GitHub runs it, after the tests.
    private async Task<object> PublishAsync()
    {
        List<string> published = [];
        foreach (ContainerEngine engine in _engines.Values.Select(entry => entry.Engine).OfType<ContainerEngine>())
        {
            foreach (Dataset dataset in _datasets.Where(dataset => _engines[engine.Name].Description.Offers(engine.Name, dataset)))
            {
                // Only what the tests prepared: they leave out the databases that are too large to build on GitHub.
                Dataset held = dataset.For(engine.Name);
                if (await engine.IsPreparedAsync(held).ConfigureAwait(false) && await engine.PublishAsync(held).ConfigureAwait(false) is { } name)
                {
                    published.Add(name);
                }
            }
        }

        return new { published };
    }

    // Not in the usage text: only someone who changes a backup runs it, to write down what its tables hold.
    private async Task<object> RecordAsync(string name)
    {
        (IDatabaseEngine engine, Dataset dataset) = FindDatabase(name);
        if (dataset.Description.Backup is null)
        {
            throw new NestException(NestExitCode.NotUnderstood, $"{name} is compared with its rows, so there is nothing to record.", $"scowl-nest verify {name}");
        }

        DatabaseSet set = await StartSetAsync([name], TimeSpan.FromMinutes(60)).ConfigureAwait(false);
        try
        {
            return new { recorded = await new DatabaseCheck(engine, dataset, set.Databases[0], _storage).RecordAsync().ConfigureAwait(false) };
        }
        finally
        {
            await StopSetAsync(set).ConfigureAwait(false);
        }
    }

    // Not in the usage text: only someone who publishes the rows of a backup runs it.
    private async Task<object> ExportAsync(string name, string file)
    {
        (IDatabaseEngine engine, Dataset dataset) = FindDatabase(name);
        if (dataset.Description.Backup is null)
        {
            throw new NestException(NestExitCode.NotUnderstood, $"{name} has its rows already, so there is nothing to export.", $"scowl-nest describe {name}");
        }

        DatabaseSet set = await StartSetAsync([name], TimeSpan.FromMinutes(180)).ConfigureAwait(false);
        try
        {
            long rows = await new DatabaseCheck(engine, dataset, set.Databases[0], _storage).ExportAsync(Path.GetFullPath(file)).ConfigureAwait(false);
            await using FileStream written = File.OpenRead(file);
            return new { exported = Path.GetFullPath(file), rows, bytes = written.Length, sha256 = Convert.ToHexStringLower(await System.Security.Cryptography.SHA256.HashDataAsync(written).ConfigureAwait(false)) };
        }
        finally
        {
            await StopSetAsync(set).ConfigureAwait(false);
        }
    }

    private async Task<object> UpAsync(IReadOnlyList<string> arguments)
    {
        (List<string> names, int minutes) = ReadUpArguments(arguments);
        DatabaseSet set = await StartSetAsync(names, TimeSpan.FromMinutes(minutes)).ConfigureAwait(false);
        return new
        {
            id = set.Id,
            stopsAt = set.StopsAt,
            databases = set.Databases.Select(database => new { database.Database, database.Connection, database.AdminConnection, database.Parts }),
            next = $"scowl-nest down {set.Id}",
        };
    }

    private async Task<object> StatusAsync()
    {
        await StopOldSetsAsync().ConfigureAwait(false);
        return new
        {
            memoryLimitMb = ReadMemoryLimit(),
            sets = _storage.ReadSets().Select(set => new { set.Id, set.StopsAt, databases = set.Databases.Select(database => database.Database) }),
        };
    }

    private async Task<object> DownAsync(string id)
    {
        await StopOldSetsAsync().ConfigureAwait(false);
        if (_storage.ReadSets().FirstOrDefault(candidate => candidate.Id == id) is not { } set)
        {
            // Stopping twice is not an error, because the set may have stopped itself first.
            return new { stopped = Array.Empty<string>(), note = $"Nothing with the ID {id} is running." };
        }

        await StopSetAsync(set).ConfigureAwait(false);
        return new { stopped = set.Databases.Select(database => database.Database) };
    }

    private async Task<object> VerifyAsync(string name)
    {
        (IDatabaseEngine engine, Dataset dataset) = FindDatabase(name);
        DatabaseSet set = await StartSetAsync([name], TimeSpan.FromMinutes(180)).ConfigureAwait(false);
        try
        {
            DatabaseCheck check = new(engine, dataset, set.Databases[0], _storage);
            IReadOnlyList<string> wrong = await check.RunAsync().ConfigureAwait(false);

            return wrong.Count == 0
                ? new { verified = name, tables = dataset.Tables.Count, knownAnswers = dataset.Description.Facts.Count, rowsCompared = check.RowsCompared, comparedWith = check.ComparedWith }
                : throw new NestException(NestExitCode.Failed, $"{name} is not what its files say. {string.Join(". ", wrong)}.", $"Correct the files in Datasets/{dataset.Name}.");
        }
        finally
        {
            await StopSetAsync(set).ConfigureAwait(false);
        }
    }

    private async Task<DatabaseSet> StartSetAsync(IReadOnlyList<string> names, TimeSpan lifetime)
    {
        List<(IDatabaseEngine Engine, Dataset Dataset)> wanted = [.. names.Select(FindDatabase)];
        List<string> missing = [];
        foreach ((IDatabaseEngine engine, Dataset dataset) in wanted.Distinct())
        {
            if (!await engine.IsPreparedAsync(dataset).ConfigureAwait(false))
            {
                missing.Add($"{engine.Name}/{dataset.Name}");
            }
        }

        if (missing.Count > 0)
        {
            throw new NestException(NestExitCode.NotPrepared, $"Not prepared on this computer yet: {string.Join(", ", missing)}.", $"Run this in the background, it can take minutes: scowl-nest prepare {string.Join(' ', missing)}");
        }

        await StopOldSetsAsync().ConfigureAwait(false);
        DatabaseSet set = new(Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(4)), DateTimeOffset.UtcNow + lifetime, []);

        // Only one scowl-nest at a time looks at the memory and starts, or two could both take the last of it.
        using (await _storage.LockAsync("start", LongestStart).ConfigureAwait(false))
        {
            await CheckMemoryAsync(wanted.Sum(entry => _engines[entry.Engine.Name].Description.MemoryMb)).ConfigureAwait(false);
            try
            {
                foreach ((IDatabaseEngine engine, Dataset dataset) in wanted)
                {
                    set = set with { Databases = [.. set.Databases, await engine.StartAsync(dataset, set.Id, set.Databases.Count + 1, lifetime).ConfigureAwait(false)] };
                    _storage.SaveSet(set);
                }
            }
            catch
            {
                await StopSetAsync(set).ConfigureAwait(false);
                throw;
            }
        }

        try
        {
            await Task.WhenAll(wanted.Zip(set.Databases, (entry, database) => WaitAsync(entry.Engine, entry.Dataset, database))).ConfigureAwait(false);
            return set;
        }
        catch
        {
            await StopSetAsync(set).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Waits until a copy answers a query.</summary>
    /// <param name="engine">Its engine.</param>
    /// <param name="dataset">Its dataset.</param>
    /// <param name="database">The copy.</param>
    /// <returns>A task that ends when it answers. It fails when the server ends first, or takes too long.</returns>
    public static async Task WaitAsync(IDatabaseEngine engine, Dataset dataset, RunningDatabase database)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentNullException.ThrowIfNull(database);

        // A dataset that is being added has no tables in its files yet, and starting it is how they are found.
        string question = dataset.Tables.Count == 0 ? "SELECT 1" : $"SELECT COUNT(*) FROM {engine.QuoteTable(dataset.Tables[0].Name)}";
        for (DateTimeOffset end = DateTimeOffset.UtcNow + LongestStart; await engine.AskAsync(dataset, database, question).ConfigureAwait(false) is null;)
        {
            string? why = await engine.WhyEndedAsync(database).ConfigureAwait(false);
            if (why is not null || DateTimeOffset.UtcNow > end || !await engine.IsThereAsync(database).ConfigureAwait(false))
            {
                string wrong = $"{database.Database} did not start answering.";
                throw new NestException(NestExitCode.Failed, why is null ? wrong : $"{wrong} {why}", "The computer may be too busy. Try again, or with fewer databases.");
            }

            await Task.Delay(500).ConfigureAwait(false);
        }
    }

    private async Task CheckMemoryAsync(int wanted)
    {
        if (wanted == 0)
        {
            return;
        }

        int limit = ReadMemoryLimit();
        int inUse = await Docker.ReadMemoryInUseAsync().ConfigureAwait(false);
        if (inUse + wanted > limit)
        {
            throw new NestException(
                NestExitCode.NoMemoryLeft,
                $"This needs {wanted} MB. {inUse} MB of the {limit} MB for all agents together is in use.",
                wanted > limit ? "Start fewer at once." : "Wait until another agent stops its set (scowl-nest status shows when), or use sqlite/, which needs none.");
        }
    }

    // Containers stop themselves. This removes the notes about them, and the copies of files, which cannot.
    private async Task StopOldSetsAsync()
    {
        foreach (DatabaseSet set in _storage.ReadSets().Where(set => set.StopsAt < DateTimeOffset.UtcNow))
        {
            try
            {
                await StopSetAsync(set).ConfigureAwait(false);
            }
            catch (NestException)
            {
                // Its file is still open, or Docker is not running. The next command tries again.
            }
        }
    }

    private async Task StopSetAsync(DatabaseSet set)
    {
        await Task.WhenAll(set.Databases.Select(database => _engines[database.Database.Split('/')[0]].Engine.StopAsync(database))).ConfigureAwait(false);
        _storage.ForgetSet(set.Id);
    }

    private (IDatabaseEngine Engine, Dataset Dataset) FindDatabase(string name)
    {
        string[] parts = name.Split('/');
        return parts.Length == 2
            && _engines.TryGetValue(parts[0], out (IDatabaseEngine Engine, EngineDescription Description) entry)
            && _datasets.FirstOrDefault(dataset => dataset.Name == parts[1] && entry.Description.Offers(parts[0], dataset)) is { } found
                ? (entry.Engine, found.For(parts[0]))
                : throw new NestException(NestExitCode.NotUnderstood, $"There is no database {name}.", "scowl-nest list");
    }

    private static (List<string> Names, int Minutes) ReadUpArguments(IReadOnlyList<string> arguments)
    {
        List<string> names = [.. arguments];
        int minutes = 60;
        int option = names.IndexOf("--minutes");
        if (option >= 0)
        {
            if (option + 1 == names.Count || !int.TryParse(names[option + 1], NumberStyles.None, CultureInfo.InvariantCulture, out minutes) || minutes is < 1 or > LongestMinutes)
            {
                throw new NestException(NestExitCode.NotUnderstood, $"--minutes needs a whole number from 1 to {LongestMinutes}.", Usage);
            }

            names.RemoveRange(option, 2);
        }

        return names.Count > 0 ? (names, minutes) : throw new NestException(NestExitCode.NotUnderstood, "No database was named.", "scowl-nest list");
    }

    private static int ReadMemoryLimit() =>
        int.TryParse(Environment.GetEnvironmentVariable("SCOWL_NEST_MEMORY_GB"), NumberStyles.None, CultureInfo.InvariantCulture, out int gigabytes) ? gigabytes * 1024 : 16 * 1024;
}
