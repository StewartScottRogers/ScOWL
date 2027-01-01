using System.Diagnostics;
using System.Xml.Linq;

namespace ScOWL.Nest.UnitTests;

/// <summary>Keeps this repository to its purpose.</summary>
[TestClass]
public sealed class RepositoryTests
{
    private const string Purpose = "**Purpose: ScOWL-Nest gives agents loaded, throwaway test databases, any mix, in parallel. It holds no ontology files and knows nothing about ScOWL's questions.**";
    private const int LargestFile = 1024 * 1024;

    private static readonly NestRepository Repository = NestRepository.Find();

    private static readonly Dictionary<string, string> Misplaced = new(StringComparer.OrdinalIgnoreCase)
    {
        [".ttl"] = "ScOWL-Wisdom",
        [".owl"] = "ScOWL-Wisdom",
        [".rdf"] = "ScOWL-Wisdom",
        [".rq"] = "ScOWL-Wisdom",
        [".sparql"] = "ScOWL-Wisdom",
        [".bak"] = "a download in dataset.json",
        [".mdf"] = "a download in dataset.json",
        [".ldf"] = "a download in dataset.json",
        [".sqlite"] = "Datasets/<name>/rows as text",
        [".db"] = "Datasets/<name>/rows as text",
        [".tar"] = "nowhere: prepare builds images",
    };

    [TestMethod]
    public void AgentsAreToldThePurposeFirst()
    {
        string[] lines = File.ReadAllLines(Path.Combine(Repository.Root, "AGENTS.md"));

        Assert.AreEqual(Purpose, lines[2], "The purpose is Stewart's. Do not change it here or in AGENTS.md without asking.");
        Assert.AreEqual("@AGENTS.md", File.ReadAllText(Path.Combine(Repository.Root, "CLAUDE.md")).Trim(), "Claude Code reads CLAUDE.md, which must load AGENTS.md.");
    }

    [TestMethod]
    public void NothingIsInTheWrongRepository()
    {
        List<string> wrong = [];
        foreach (string file in ReadFilesOfGit())
        {
            FileInfo info = new(Path.Combine(Repository.Root, file));
            if (Misplaced.TryGetValue(info.Extension, out string? place))
            {
                wrong.Add($"{file} belongs in {place}");
            }
            else if (info.Exists && info.Length > LargestFile)
            {
                wrong.Add($"{file} is over 1 MB. Let prepare make or download it");
            }
        }

        Assert.IsEmpty(wrong, string.Join(Environment.NewLine, wrong));
    }

    [TestMethod]
    public void EveryDatasetIsDescribedCompletely()
    {
        foreach (Dataset dataset in Repository.ReadDatasets())
        {
            Assert.IsNotEmpty(dataset.Description.Licence, dataset.Name);
            Assert.IsNotEmpty(dataset.Description.Facts, $"{dataset.Name} needs known answers.");
            Assert.IsNotEmpty(dataset.Tables, $"{dataset.Name} needs tables.json.");
            foreach (DatasetTable table in dataset.Tables)
            {
                HashSet<string> columns = [.. table.Columns.Select(column => column.Name)];
                Assert.IsTrue(columns.IsSupersetOf(table.PrimaryKey ?? []), $"{dataset.Name}: the key of {table.Name}");
                foreach (DatasetForeignKey link in table.ForeignKeys ?? [])
                {
                    DatasetTable target = dataset.Tables.Single(candidate => candidate.Name == link.Table);
                    Assert.IsTrue(columns.IsSupersetOf(link.Columns) && target.Columns.Select(column => column.Name).ToHashSet().IsSupersetOf(link.References), $"{dataset.Name}: {table.Name} to {link.Table}");
                }

                if (dataset.Description is { Backup: null, Download: null })
                {
                    Assert.HasCount((int)table.Rows, dataset.ReadRows(null)[table.Name], $"{dataset.Name}: rows of {table.Name}");
                }
            }
        }
    }

    [TestMethod]
    public void TheSolutionListsEveryFile()
    {
        HashSet<string> listed = [.. XDocument.Load(Path.Combine(Repository.Root, "ScOWL-Nest.slnx"))
            .Descendants()
            .Where(element => element.Name.LocalName is "File" or "Project")
            .Select(element => element.Attribute("Path")!.Value)];
        string[] projectFolders = [.. listed
            .Where(path => path.EndsWith("proj", StringComparison.Ordinal) && !path.StartsWith(".github/", StringComparison.Ordinal))
            .Select(path => path[..(path.LastIndexOf('/') + 1)])];

        // A project shows its own folder, and the solution file is the list itself.
        string[] files = [.. ReadFilesOfGit()
            .Where(file => File.Exists(Path.Combine(Repository.Root, file)))
            .Where(file => file != "ScOWL-Nest.slnx" && !projectFolders.Any(folder => file.StartsWith(folder, StringComparison.Ordinal)))];
        string[] missing = [.. files.Where(file => !listed.Contains(file))];
        string[] gone = [.. listed.Where(path => !File.Exists(Path.Combine(Repository.Root, path)))];

        Assert.IsEmpty(missing, $"Add to ScOWL-Nest.slnx: {string.Join(", ", missing)}");
        Assert.IsEmpty(gone, $"Remove from ScOWL-Nest.slnx: {string.Join(", ", gone)}");
    }

    // Files that git does not know yet count as well, so the test fails before the commit.
    private static string[] ReadFilesOfGit()
    {
        ProcessStartInfo start = new("git", ["-c", "core.quotePath=false", "ls-files", "--cached", "--others", "--exclude-standard"])
        {
            WorkingDirectory = Repository.Root,
            RedirectStandardOutput = true,
        };
        using Process git = Process.Start(start)!;
        string files = git.StandardOutput.ReadToEnd();
        git.WaitForExit();
        Assert.AreEqual(0, git.ExitCode);
        return files.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }
}
