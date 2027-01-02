using ScOWL.Api;

namespace ScOWL.Wisdom.Contracts;

/// <summary>What an ontology promises about one database: its names are there, and its questions get their checked answers.</summary>
public abstract class ContractTests
{
    private static readonly Lazy<Task<Database>> Running = new(() => Database.OpenAsync(Pair.Current));

    /// <summary>Gets the questions of the ontology, by file name.</summary>
    public static IEnumerable<object[]> Questions =>
        Directory.GetFiles(Path.Combine(Pair.Current.Folder, "questions"), "*.rq")
            .Order(StringComparer.Ordinal)
            .Select(file => new object[] { Path.GetFileNameWithoutExtension(file) });

    [ClassCleanup(InheritanceBehavior.BeforeEachDerivedClass)]
    public static async Task StopDatabaseAsync()
    {
        if (Running is { IsValueCreated: true, Value.IsCompletedSuccessfully: true })
        {
            await (await Running.Value).DisposeAsync();
        }
    }

    [TestMethod]
    public async Task EveryNameInTheOntologyIsInTheDatabase() => await RunAsync("check", []);

    [TestMethod]
    [DynamicData(nameof(Questions))]
    public async Task QuestionHasItsCheckedAnswer(string question)
    {
        string file = Path.Combine(Pair.Current.Folder, "questions", question);
        string answer = await RunAsync("ask", ["--query-file", $"{file}.rq", "--format", "csv"]);
        Assert.IsTrue(File.Exists($"{file}.csv"), $"ScOWL answers this. Check it with plain SQL before you save it as {question}.csv:\n{answer}");
        Assert.AreEqual(Normalise(File.ReadAllText($"{file}.csv")), Normalise(answer));
    }

    private static async Task<string> RunAsync(string command, IReadOnlyList<string> more)
    {
        Database database = await Running.Value;
        ScOWLResult result = await ScOWLClients.CreateDefault().RunAsync(
        [
            command, "--ontology", Path.Combine(Pair.Current.Folder, "ontology"),
            "--database", Pair.Current.ScOWLName, "--connection", database.Connection, .. more,
        ]);
        Assert.AreEqual(0, result.ExitCode, $"scowl {command}: {result.StandardOutput}{result.StandardError}");
        return result.StandardOutput;
    }

    private static string Normalise(string text) => text.ReplaceLineEndings("\n").TrimEnd('\n');
}
