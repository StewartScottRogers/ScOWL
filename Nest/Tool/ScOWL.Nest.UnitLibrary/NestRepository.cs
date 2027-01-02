namespace ScOWL.Nest;

/// <summary>The checkout of this repository, where the datasets and engines are described.</summary>
/// <param name="root">The checkout's top folder.</param>
public sealed class NestRepository(string root)
{
    /// <summary>Gets the checkout's top folder.</summary>
    public string Root { get; } = root;

    /// <summary>Finds the checkout that this program was built in.</summary>
    /// <returns>The repository.</returns>
    public static NestRepository Find()
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (Directory.Exists(Path.Combine(folder.FullName, "Datasets")) && Directory.Exists(Path.Combine(folder.FullName, "Engines")))
            {
                return new NestRepository(folder.FullName);
            }
        }

        throw new NestException(NestExitCode.Failed, "This program is not inside a ScOWL-Nest checkout.", "Run the scowl-nest file at the top of a checkout.");
    }

    /// <summary>Reads every dataset.</summary>
    /// <returns>The datasets, by name.</returns>
    public IReadOnlyList<Dataset> ReadDatasets() =>
        [.. Directory.GetDirectories(Path.Combine(Root, "Datasets")).Order(StringComparer.Ordinal).Select(ReadDataset)];

    /// <summary>Gives the folder with an engine's files.</summary>
    /// <param name="engine">The engine's name.</param>
    /// <returns>The full path.</returns>
    public string EngineFolder(string engine) => Path.Combine(Root, "Engines", engine);

    private static Dataset ReadDataset(string folder)
    {
        string description = Path.Combine(folder, "dataset.json");
        string tables = Path.Combine(folder, "tables.json");
        return new Dataset(
            Path.GetFileName(folder),
            folder,
            NestJson.Read<DatasetDescription>(File.ReadAllText(description), description),
            NestJson.Read<IReadOnlyList<DatasetTable>>(File.ReadAllText(tables), tables));
    }
}
