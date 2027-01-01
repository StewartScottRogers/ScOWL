using System.Net.Sockets;
using System.Text.Json;

namespace ScOWL.Nest.IntegrationTests;

/// <summary>The servers in Docker, used as several agents at once use it. The first run also builds the images.</summary>
[TestClass]
public sealed class ContainerTests
{
    private static readonly string[] Names = ["postgres/gaps", "postgres/names", "postgres/chinook", "sqlserver/gaps", "sqlserver/names", "sqlserver/chinook", "sqlserver/adventureworks", "sqlserver/wideworldimporters",
        "postgres/sakila", "sqlserver/sakila", "postgres/northwind", "sqlserver/northwind",
        "mariadb/gaps", "mariadb/names", "mariadb/chinook", "mysql/gaps", "mysql/names", "mysql/chinook",
        "firebird/gaps", "firebird/names", "firebird/chinook"];
    // Left out as too large to build on GitHub at every push: contoso, airline and everything in Oracle.

    [ClassInitialize]
    public static async Task PrepareAsync(TestContext context) => await RunAsync(NestExitCode.Done, ["prepare", "sqlite/gaps", .. Names]);

    [TestMethod]
    public async Task EveryDatabaseGivesItsKnownAnswers()
    {
        // A few at a time: all at once is more memory than all sets together may have.
        foreach (string[] some in Names.Chunk(3))
        {
            await Task.WhenAll(some.Select(name => RunAsync(NestExitCode.Done, "verify", name)));
        }
    }

    [TestMethod]
    public async Task TwoAgentsStartMixesAtTheSameTimeAndDownStopsOnlyOne()
    {
        JsonElement[] sets = await Task.WhenAll(
            RunAsync(NestExitCode.Done, "up", "sqlserver/gaps", "sqlserver/adventureworks", "sqlite/gaps", "--minutes", "5"),
            RunAsync(NestExitCode.Done, "up", "postgres/chinook", "sqlserver/names", "--minutes", "5"));
        string[] ids = [.. sets.Select(set => set.GetProperty("id").GetString()!)];
        try
        {
            int[] ports = [.. sets.SelectMany(ReadPorts)];
            Assert.HasCount(4, ports.Distinct());
            foreach (int port in ports)
            {
                await ConnectAsync(port);
            }

            await RunAsync(NestExitCode.Done, "down", ids[0]);

            Assert.IsEmpty(await ReadContainersAsync(ids[0]));
            Assert.HasCount(2, await ReadContainersAsync(ids[1]));
            await ConnectAsync(ReadPorts(sets[1]).First());
        }
        finally
        {
            await Task.WhenAll(ids.Select(id => RunAsync(NestExitCode.Done, "down", id)));
        }

        Assert.IsEmpty(await ReadContainersAsync(ids[1]));
    }

    [TestMethod]
    public async Task MoreThanTheMemoryAllowsIsRefusedAndStartsNothing()
    {
        JsonElement error = await RunAsync(NestExitCode.NoMemoryLeft, ["up", .. Enumerable.Repeat("sqlserver/gaps", 60)]);

        Assert.Contains("Start fewer", error.GetProperty("next").GetString()!);
    }

    [TestMethod]
    [DataRow("postgres")]
    [DataRow("sqlserver")]
    [DataRow("mariadb")]
    [DataRow("mysql")]
    [DataRow("firebird")]
    public async Task ADatabaseStopsItselfAndItsReaderCannotWrite(string name)
    {
        NestRepository repository = NestRepository.Find();
        NestStorage storage = NestStorage.Find();
        ContainerEngine engine = name switch
        {
            "postgres" => new PostgresEngine(repository, storage, new EngineDescription("test", "container", 512)),
            "mariadb" => new MariaDbEngine(repository, storage, new EngineDescription("test", "container", 512)),
            "mysql" => new MySqlEngine(repository, storage, new EngineDescription("test", "container", 1024)),
            "firebird" => new FirebirdEngine(repository, storage, new EngineDescription("test", "container", 512)),
            _ => new SqlServerEngine(repository, storage, new EngineDescription("test", "container", 2560)),
        };
        Dataset gaps = repository.ReadDatasets().Single(dataset => dataset.Name == "gaps");
        RunningDatabase database = await engine.StartAsync(gaps, $"test{Environment.ProcessId}-{name}", 1, TimeSpan.FromSeconds(25));
        try
        {
            string? books = null;
            for (int tries = 0; tries < 80 && books is null; tries++)
            {
                books = await engine.AskAsync(gaps, database, "SELECT COUNT(*) FROM \"book\"");
                await Task.Delay(250);
            }

            Assert.AreEqual("5", books);
            Assert.IsNull(await engine.AskAsync(gaps, database, "DELETE FROM \"book\"; SELECT 1"));

            for (int tries = 0; tries < 100 && await engine.IsThereAsync(database); tries++)
            {
                await Task.Delay(500);
            }

            Assert.IsFalse(await engine.IsThereAsync(database), "It should have stopped after 25 seconds.");
        }
        finally
        {
            await engine.StopAsync(database);
        }
    }

    [TestMethod]
    public async Task AServerThatEndsWhileStartingSaysWhy()
    {
        NestRepository repository = NestRepository.Find();
        BrokenEngine engine = new(repository, NestStorage.Find(), new EngineDescription("test", "container", 512));
        Dataset gaps = repository.ReadDatasets().Single(dataset => dataset.Name == "gaps");

        // The image of postgres/gaps, with a command in place of the server that prints and fails.
        string set = $"test{Environment.ProcessId}-broken";
        RunningDatabase database = await engine.StartAsync(gaps, set, 1, TimeSpan.FromMinutes(5));
        try
        {
            NestException error = await Assert.ThrowsExactlyAsync<NestException>(() => NestCommands.WaitAsync(engine, gaps, database));

            Assert.Contains("exit code 7", error.Message);
            Assert.Contains("nest-test-printed", error.Message);
            Assert.Contains("nest-test-logged", error.Message);
        }
        finally
        {
            await engine.StopAsync(database);
        }

        Assert.IsEmpty(await ReadContainersAsync(set));
    }

    private static IEnumerable<int> ReadPorts(JsonElement set) => set.GetProperty("databases").EnumerateArray()
        .Where(database => database.GetProperty("parts").TryGetProperty("port", out _))
        .Select(database => int.Parse(database.GetProperty("parts").GetProperty("port").GetString()!));

    private static async Task ConnectAsync(int port)
    {
        using TcpClient client = new();
        await client.ConnectAsync("127.0.0.1", port);
    }

    private static async Task<string[]> ReadContainersAsync(string id) =>
        (await Docker.RunAsync("ps", "--all", "--quiet", "--filter", $"label={Docker.Label}={id}")).Split('\n', StringSplitOptions.RemoveEmptyEntries);

    private static async Task<JsonElement> RunAsync(NestExitCode expected, params string[] arguments)
    {
        using StringWriter output = new();
        using StringWriter error = new();
        int exitCode = await new NestCommands(NestRepository.Find(), output, error).RunAsync(arguments);
        Assert.AreEqual(expected, (NestExitCode)exitCode, error.ToString());
        return JsonDocument.Parse(exitCode == 0 ? output.ToString() : error.ToString()).RootElement;
    }
}
