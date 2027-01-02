using System.Data.Common;
using System.Text.Json;

namespace ScOWL.Nest.UnitTests;

/// <summary>The commands, with the engines that need no Docker.</summary>
[TestClass]
public sealed class NestCommandsTests
{
    private readonly NestStorage _storage = new(Directory.CreateTempSubdirectory("scowl-nest-test-").FullName);

    [TestCleanup]
    public void RemoveStorage() => Directory.Delete(_storage.Root, recursive: true);

    [TestMethod]
    [DataRow("sqlite/gaps")]
    [DataRow("sqlite/names")]
    [DataRow("duckdb/gaps")]
    [DataRow("duckdb/names")]
    public async Task AFileDatabaseGivesItsKnownAnswers(string database)
    {
        await RunAsync(NestExitCode.Done, "prepare", database);

        JsonElement result = await RunAsync(NestExitCode.Done, "verify", database);

        Assert.AreEqual(database, result.GetProperty("verified").GetString());
    }

    [TestMethod]
    [DataRow("sqlite")]
    [DataRow("duckdb")]
    public async Task TheReadersConnectionToAFileCannotWrite(string name)
    {
        await RunAsync(NestExitCode.Done, "prepare", $"{name}/gaps");
        FileEngine engine = name == "sqlite" ? new SqliteEngine(_storage) : new DuckDbEngine(_storage);
        Dataset gaps = NestRepository.Find().ReadDatasets().Single(dataset => dataset.Name == "gaps");
        RunningDatabase database = await engine.StartAsync(gaps, "test", 1, TimeSpan.FromMinutes(1));
        try
        {
            DbException error = await Assert.ThrowsAsync<DbException>(() => engine.AskAsync(gaps, database, "DELETE FROM loan"));

            Assert.Contains("read", error.Message.ToLowerInvariant());
        }
        finally
        {
            await engine.StopAsync(database);
        }
    }

    [TestMethod]
    public async Task TwoCopiesOfTheSameDatabaseAreSeparateAndDownStopsOneSet()
    {
        await RunAsync(NestExitCode.Done, "prepare", "sqlite/gaps");
        JsonElement mine = await RunAsync(NestExitCode.Done, "up", "sqlite/gaps", "sqlite/gaps");
        JsonElement other = await RunAsync(NestExitCode.Done, "up", "sqlite/gaps", "--minutes", "5");
        Assert.HasCount(4, Directory.GetFiles(_storage.Root, "*.sqlite", SearchOption.AllDirectories), "one prepared, three copies");

        await RunAsync(NestExitCode.Done, "down", mine.GetProperty("id").GetString()!);

        JsonElement status = await RunAsync(NestExitCode.Done, "status");
        Assert.AreEqual(other.GetProperty("id").GetString(), status.GetProperty("sets").EnumerateArray().Single().GetProperty("id").GetString());
        Assert.HasCount(2, Directory.GetFiles(_storage.Root, "*.sqlite", SearchOption.AllDirectories));
    }

    [TestMethod]
    [DataRow(null, "dataset.json")]
    [DataRow("Run: dotnet build", "Run: dotnet build")]
    public async Task ACheckoutThatCannotBeReadIsAnErrorInJson(string? rebuild, string next)
    {
        string folder = Path.Combine(_storage.Root, "Datasets", "newer");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "dataset.json"), """{ "fromALaterVersion": 1 }""");
        using StringWriter output = new();
        using StringWriter error = new();

        int exitCode = await NestCommands.StartAsync(() => new NestRepository(_storage.Root), ["list"], output, error, rebuild);

        Assert.AreEqual((int)NestExitCode.Failed, exitCode);
        using JsonDocument report = JsonDocument.Parse(error.ToString());
        Assert.Contains("dataset.json", report.RootElement.GetProperty("error").GetString()!);
        Assert.Contains(next, report.RootElement.GetProperty("next").GetString()!);
        Assert.AreEqual(string.Empty, output.ToString());
    }

    [TestMethod]
    public async Task PrepareWithoutRoomIsRefusedAndSaysWhatItNeeds()
    {
        using StringWriter error = new();
        NestCommands commands = new(NestRepository.Find(), TextWriter.Null, error, _storage, () => 5);

        int exitCode = await commands.RunAsync(["prepare", "sqlite/gaps"]);

        Assert.AreEqual((int)NestExitCode.NoDiskLeft, exitCode);
        using JsonDocument report = JsonDocument.Parse(error.ToString());
        string message = report.RootElement.GetProperty("error").GetString()!;
        Assert.Contains("needs up to 100 MB", message);
        Assert.Contains("5 MB are free", message);
        Assert.AreEqual(0, Directory.GetFiles(_storage.Root, "*.sqlite", SearchOption.AllDirectories).Length);
    }

    [TestMethod]
    public async Task ADatabaseThatIsPreparedAlreadyIsNotRefused()
    {
        await RunAsync(NestExitCode.Done, "prepare", "sqlite/gaps");
        NestCommands commands = new(NestRepository.Find(), TextWriter.Null, TextWriter.Null, _storage, () => 0);

        int exitCode = await commands.RunAsync(["prepare", "sqlite/gaps"]);

        Assert.AreEqual((int)NestExitCode.Done, exitCode);
    }

    [TestMethod]
    public async Task EveryDatabaseSaysHowMuchDiskItNeeds()
    {
        JsonElement result = await RunAsync(NestExitCode.Done, "list");

        foreach (JsonElement database in result.GetProperty("databases").EnumerateArray())
        {
            Assert.IsGreaterThan(0, database.GetProperty("diskMb").GetInt32(), database.GetProperty("database").GetString());
        }
    }

    [TestMethod]
    public async Task ASetWhoseTimeIsUpIsRemovedByTheNextCommand()
    {
        string copy = _storage.PathTo("copies", "old.sqlite");
        await File.WriteAllTextAsync(copy, string.Empty);
        _storage.SaveSet(new DatabaseSet("old", DateTimeOffset.UtcNow.AddMinutes(-1), [new RunningDatabase("sqlite/gaps", copy, "x", "x")]));

        JsonElement status = await RunAsync(NestExitCode.Done, "status");

        Assert.AreEqual(0, status.GetProperty("sets").GetArrayLength());
        Assert.IsFalse(File.Exists(copy));
    }

    [TestMethod]
    [DataRow(NestExitCode.NotPrepared, "scowl-nest prepare sqlite/names", "up", "sqlite/names")]
    [DataRow(NestExitCode.NotUnderstood, "scowl-nest list", "up", "sqlite/nothing")]
    [DataRow(NestExitCode.NotUnderstood, "scowl-nest list", "up", "gaps")]
    [DataRow(NestExitCode.NotUnderstood, "--minutes", "up", "sqlite/gaps", "--minutes", "0")]
    [DataRow(NestExitCode.NotUnderstood, "scowl-nest list", "up", "--minutes", "5")]
    [DataRow(NestExitCode.NotUnderstood, "scowl-nest list", "start", "sqlite/gaps")]
    [DataRow(NestExitCode.Failed, "scowl-nest describe sqlite/gaps", "describe", "sqlite/gaps", "nothing")]
    public async Task AnErrorSaysWhatToDoNext(NestExitCode exitCode, string next, params string[] arguments)
    {
        JsonElement error = await RunAsync(exitCode, arguments);

        Assert.IsNotEmpty(error.GetProperty("error").GetString()!);
        Assert.Contains(next, error.GetProperty("next").GetString()!);
    }

    [TestMethod]
    public async Task StoppingAnUnknownSetIsNotAnError()
    {
        JsonElement result = await RunAsync(NestExitCode.Done, "down", "0000");

        Assert.AreEqual(0, result.GetProperty("stopped").GetArrayLength());
    }

    [TestMethod]
    public async Task DescribeGivesTheColumnsOfATable()
    {
        JsonElement table = await RunAsync(NestExitCode.Done, "describe", "sqlserver/adventureworks", "sales.customer");

        Assert.AreEqual("Sales.Customer", table.GetProperty("name").GetString());
        Assert.Contains("PersonID", table.GetProperty("columns").EnumerateArray().Select(column => column.GetProperty("name").GetString()));
    }

    private async Task<JsonElement> RunAsync(NestExitCode expected, params string[] arguments)
    {
        using StringWriter output = new();
        using StringWriter error = new();
        int exitCode = await new NestCommands(NestRepository.Find(), output, error, _storage).RunAsync(arguments);
        Assert.AreEqual(expected, (NestExitCode)exitCode, error.ToString());
        return JsonDocument.Parse(exitCode == 0 ? output.ToString() : error.ToString()).RootElement;
    }
}
