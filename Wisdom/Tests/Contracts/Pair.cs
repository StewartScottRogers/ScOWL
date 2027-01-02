using System.Reflection;

namespace ScOWL.Wisdom.Contracts;

/// <summary>The ontology and the database that the running test project is about, from its name: Chinook.Sqlite.</summary>
internal sealed record Pair(string Ontology, string Engine)
{
    public static Pair Current { get; } = Read(Assembly.GetEntryAssembly()!.GetName().Name!);

    public string Folder { get; } = Path.Combine(FindRoot(), "Ontologies", Ontology);

    /// <summary>ScOWL-Nest and ScOWL call one engine by different names.</summary>
    public string ScOWLName => Engine == "postgres" ? "postgresql" : Engine;

    public bool IsFile => Engine is "sqlite" or "duckdb";

    private static Pair Read(string project)
    {
        string[] parts = project.ToLowerInvariant().Split('.');
        return new Pair(parts[0], parts[1]);
    }

    private static string FindRoot()
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (Directory.Exists(Path.Combine(folder.FullName, "Ontologies")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException("The tests run inside a checkout of ScOWL-Wisdom.");
    }
}
