using System.Security.Cryptography;

namespace ScOWL.Nest;

/// <summary>Databases that were started together.</summary>
/// <param name="Id">The ID that stops them.</param>
/// <param name="StopsAt">When they stop by themselves.</param>
/// <param name="Databases">The databases.</param>
public sealed record DatabaseSet(string Id, DateTimeOffset StopsAt, IReadOnlyList<RunningDatabase> Databases);

/// <summary>The folder outside git where downloads, prepared files and running sets are kept on this computer.</summary>
/// <param name="root">The folder.</param>
public sealed class NestStorage(string root)
{
    /// <summary>Gets the folder for everything that is kept between runs.</summary>
    public string Root { get; } = root;

    /// <summary>Finds the folder: SCOWL_NEST_HOME, or else one for this user.</summary>
    /// <returns>The storage.</returns>
    public static NestStorage Find() => new(
        Environment.GetEnvironmentVariable("SCOWL_NEST_HOME") is { Length: > 0 } home
            ? home
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "scowl-nest"));

    /// <summary>Gives a path in this folder, and makes the folders on the way.</summary>
    /// <param name="parts">The path, from this folder.</param>
    /// <returns>The full path.</returns>
    public string PathTo(params string[] parts)
    {
        string path = Path.Combine([Root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path;
    }

    /// <summary>Waits until no other scowl-nest on this computer holds the same lock.</summary>
    /// <param name="name">The lock's name.</param>
    /// <param name="wait">How long to wait at most.</param>
    /// <returns>The lock, which ends when it is disposed.</returns>
    public async Task<IDisposable> LockAsync(string name, TimeSpan wait)
    {
        string file = PathTo("locks", name);
        for (DateTimeOffset end = DateTimeOffset.UtcNow + wait; ;)
        {
            try
            {
                return new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (DateTimeOffset.UtcNow < end)
            {
                await Task.Delay(100).ConfigureAwait(false);
            }
            catch (IOException)
            {
                throw new NestException(NestExitCode.Failed, $"Another scowl-nest was busy for {wait.TotalSeconds:0} seconds.", "Try the same command again.");
            }
        }
    }

    /// <summary>Downloads a file once, and checks that it is the one that was meant.</summary>
    /// <param name="backup">What to download.</param>
    /// <returns>The file's path.</returns>
    public async Task<string> DownloadAsync(DatasetBackup backup)
    {
        ArgumentNullException.ThrowIfNull(backup);
        string file = PathTo("downloads", $"{backup.Sha256}.bak");
        using IDisposable only = await LockAsync($"download-{backup.Sha256}", TimeSpan.FromMinutes(30)).ConfigureAwait(false);
        if (File.Exists(file))
        {
            return file;
        }

        string partial = $"{file}.partial";
        using (HttpClient client = new() { Timeout = TimeSpan.FromMinutes(30) })
        await using (Stream source = await client.GetStreamAsync(new Uri(backup.Url)).ConfigureAwait(false))
        await using (FileStream target = File.Create(partial))
        {
            await source.CopyToAsync(target).ConfigureAwait(false);
        }

        await using (FileStream written = File.OpenRead(partial))
        {
            string hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(written).ConfigureAwait(false));
            if (hash != backup.Sha256)
            {
                throw new NestException(NestExitCode.Failed, $"{backup.Url} has changed: its SHA-256 is {hash}.", "Look at what changed there. Then correct sha256 in dataset.json.");
            }
        }

        File.Move(partial, file);
        return file;
    }

    /// <summary>Writes down a set, so that any later command can stop it.</summary>
    /// <param name="set">The set.</param>
    public void SaveSet(DatabaseSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        File.WriteAllText(SetFile(set.Id), NestJson.Write(set));
    }

    /// <summary>Forgets a set.</summary>
    /// <param name="id">The set's ID.</param>
    public void ForgetSet(string id) => File.Delete(SetFile(id));

    /// <summary>Reads the sets that were not stopped yet.</summary>
    /// <returns>The sets.</returns>
    public IReadOnlyList<DatabaseSet> ReadSets()
    {
        List<DatabaseSet> sets = [];
        foreach (string file in Directory.GetFiles(Path.GetDirectoryName(PathTo("sets", "any"))!, "*.json"))
        {
            try
            {
                sets.Add(NestJson.Read<DatabaseSet>(File.ReadAllText(file), file));
            }
            catch (FileNotFoundException)
            {
                // Another agent stopped it between the two lines above.
            }
        }

        return sets;
    }

    private string SetFile(string id) => PathTo("sets", $"{id}.json");
}
