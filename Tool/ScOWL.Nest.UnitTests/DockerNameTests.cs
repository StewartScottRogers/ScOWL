using System.Globalization;
using System.Text.RegularExpressions;

namespace ScOWL.Nest.UnitTests;

/// <summary>Docker names say what they hold (decision 23).</summary>
[TestClass]
public sealed class DockerNameTests
{
    [TestMethod]
    public void AContainerIsNamedAfterWhatIsInIt() =>
        Assert.AreEqual("scowl-nest-mariadb-sakila-3fa9c1d2-1", ContainerEngine.ContainerName("mariadb", "sakila", "3fa9c1d2", 1));

    [TestMethod]
    public void AnImageSaysWhatItHolds()
    {
        Dataset sakila = NestRepository.Find().ReadDatasets().Single(dataset => dataset.Name == "sakila");

        IReadOnlyDictionary<string, string> labels = ContainerEngine.ImageLabels("postgres", "18", sakila);

        Assert.AreEqual("postgres/18/sakila/15/46273", string.Join('/', labels["scowl-nest.engine"], labels["scowl-nest.engine-version"], labels["scowl-nest.dataset"], labels["scowl-nest.tables"], labels["scowl-nest.rows"]));
        Assert.AreEqual(sakila.Description.Licence, labels["scowl-nest.licence"]);
    }

    [TestMethod]
    public void TheReadmeImageUrlsAreThoseThatWouldBePublished()
    {
        NestRepository repository = NestRepository.Find();
        NestStorage storage = NestStorage.Find();
        EngineDescription Describe(string name)
        {
            string file = Path.Combine(repository.EngineFolder(name), "engine.json");
            return NestJson.Read<EngineDescription>(File.ReadAllText(file), file);
        }

        // The engines whose images are public. The others' private copies are pushed by hand.
        ContainerEngine[] engines =
        [
            new PostgresEngine(repository, storage, Describe("postgres")),
            new MariaDbEngine(repository, storage, Describe("mariadb")),
            new MySqlEngine(repository, storage, Describe("mysql")),
            new FirebirdEngine(repository, storage, Describe("firebird")),
        ];
        Dictionary<string, string> published = [];
        foreach (ContainerEngine engine in engines)
        {
            foreach (Dataset dataset in repository.ReadDatasets().Where(dataset => Describe(engine.Name).Offers(engine.Name, dataset)))
            {
                string url = engine.PublishedName(dataset.For(engine.Name))!;
                published[url[..url.LastIndexOf('-')]] = url;
            }
        }

        string[] wrong = [.. Regex.Matches(File.ReadAllText(Path.Combine(repository.Root, "README.md")), @"ghcr\.io/[a-z0-9./-]+/scowl-nest:[a-z0-9-]+-[0-9a-f]{12}")
            .Select(match => match.Value)
            .Where(url => !published.ContainsValue(url))
            .Select(url => $"{url} should be {published.GetValueOrDefault(url[..url.LastIndexOf('-')], "removed")}")];

        Assert.IsEmpty(wrong, $"Correct the image URLs in README.md:\n{string.Join('\n', wrong)}");
    }

    [TestMethod]
    public void EveryServerHasTheVersionOfItsBaseImage()
    {
        NestRepository repository = NestRepository.Find();
        foreach (string folder in Directory.GetDirectories(Path.Combine(repository.Root, "Engines")))
        {
            string file = Path.Combine(folder, "Dockerfile");
            if (!File.Exists(file))
            {
                continue;
            }

            string json = Path.Combine(folder, "engine.json");
            string? version = NestJson.Read<EngineDescription>(File.ReadAllText(json), json).Version;
            string tag = Regex.Match(File.ReadAllText(file), @"^FROM [^:]+:(?<tag>[^@]+)@", RegexOptions.Multiline).Groups["tag"].Value;

            Assert.IsNotNull(version, folder);

            // A tag such as lts or slim-faststart does not say the version.
            if (char.IsAsciiDigit(tag[0]))
            {
                Assert.StartsWith(version, tag, folder);
            }
        }
    }

    [TestMethod]
    public void TheReadmeListsEveryImage()
    {
        NestRepository repository = NestRepository.Find();
        List<string> images = [];
        foreach (string folder in Directory.GetDirectories(Path.Combine(repository.Root, "Engines")))
        {
            string json = Path.Combine(folder, "engine.json");
            EngineDescription engine = NestJson.Read<EngineDescription>(File.ReadAllText(json), json);
            string name = Path.GetFileName(folder);
            if (engine.Kind == "container")
            {
                images.AddRange(repository.ReadDatasets()
                    .Where(dataset => engine.Offers(name, dataset))
                    .Select(dataset => $"| `scowl-nest/testdb-{name}-{dataset.Name}` | {engine.Version} | {dataset.Tables.Count} | {dataset.Tables.Sum(table => table.Rows).ToString("N0", CultureInfo.InvariantCulture)} |"));
            }
        }

        // The server's title and the words about the data are free; the name, version and counts are not.
        string[] listed = [.. File.ReadLines(Path.Combine(repository.Root, "README.md"))
            .Where(line => line.StartsWith("| `scowl-nest/testdb-", StringComparison.Ordinal))
            .Select(line => line.Split('|', StringSplitOptions.TrimEntries))
            .Select(cell => $"| {cell[1]} | {cell[2].Split(' ')[^1]} | {cell[4]} | {cell[5]} |")];

        CollectionAssert.AreEquivalent(images, listed, "Correct the image list in README.md.");
    }
}
