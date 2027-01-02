using System.Diagnostics;

namespace ScOWL.Wisdom.Contracts;

/// <summary>Runs a published image of ScOWL-Nest, with as little of this computer as it works with.</summary>
internal static class Container
{
    // Public by design: ScOWL-Nest's decision 9.
    private const string Password = "Nest-Read-1";

    // The memory is what ScOWL-Nest gives each engine.
    private static readonly Dictionary<string, Server> Servers = new()
    {
        ["postgres"] = new(5432, 512, ["postgres"]),
        ["mariadb"] = new(3306, 512, ["mariadbd", "--datadir=/nest-data"]),
        ["mysql"] = new(3306, 1024, ["mysqld", "--datadir=/nest-data"]),
        ["firebird"] = new(3050, 512, ["/opt/firebird/bin/firebird"]),
        ["sqlserver"] = new(1433, 2560, ["/opt/mssql/bin/sqlservr"]),
        ["oracle"] = new(1521, 3072, ["container-entrypoint.sh"]),
    };

    /// <summary>A container ends itself after this, so that a test run that is killed leaves nothing behind.</summary>
    private const int LifetimeSeconds = 900;

    public static async Task<Database> StartAsync(Pair pair)
    {
        string wanted = Environment.GetEnvironmentVariable("SCOWL_WISDOM_DOCKER") ?? "";
        // Oracle needs a driver that few computers have, so "all" leaves it out.
        if (!wanted.Split(',', StringSplitOptions.TrimEntries).Any(name => name == pair.Engine || (name == "all" && pair.Engine != "oracle")))
        {
            Assert.Inconclusive($"This needs Docker. To run it, set SCOWL_WISDOM_DOCKER to {pair.Engine}{(pair.Engine == "oracle" ? "" : " or all")}.");
        }

        Server server = Servers[pair.Engine];
        string image = Image(pair);
        Slot slot = await Slot.TakeAsync(heavy: pair.Engine is "sqlserver" or "oracle");
        string name = $"scowl-wisdom-{pair.Ontology}-{pair.Engine}-{Environment.ProcessId}";
        try
        {
            await PullAsync(image);
            await DockerAsync(
            [
                "run", "--detach", "--rm", "--name", name, "--label", "scowl-wisdom", "--memory", $"{server.MemoryMb}m",
                .. pair.Engine == "sqlserver" ? ["--env", $"MSSQL_MEMORY_LIMIT_MB={server.MemoryMb - 512}"] : Array.Empty<string>(),
                .. pair.Engine == "oracle" ? ["--shm-size", "1g"] : Array.Empty<string>(),
                "--publish", $"127.0.0.1::{server.Port}", "--entrypoint", "timeout",
                image, "--kill-after=20", $"{LifetimeSeconds}", .. server.Command,
            ]);
            string address = (await DockerAsync(["port", name, $"{server.Port}/tcp"])).Split('\n')[0].Trim();
            await WaitAsync(pair, name);
            return new Database(Connection(pair, address[(address.LastIndexOf(':') + 1)..]), () => StopAsync(name, slot));
        }
        catch
        {
            await StopAsync(name, slot);
            throw;
        }
    }

    private static string Image(Pair pair)
    {
        using StreamReader list = new(typeof(Container).Assembly.GetManifestResourceStream("images.txt")!);
        return list.ReadToEnd().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Single(line => line.Contains($":{pair.Engine}-{pair.Ontology}-", StringComparison.Ordinal));
    }

    private static async Task PullAsync(string image)
    {
        if ((await TryDockerAsync(["image", "inspect", image])).ExitCode == 0)
        {
            return;
        }

        int code = 0;
        string error = "";

        // A download can be cut off on the way, so it is tried three times. A refusal is not.
        for (int tries = 0; tries < 3; tries++)
        {
            (code, _, error) = await TryDockerAsync(["pull", "--quiet", image]);
            if (code == 0)
            {
                return;
            }

            if (image.Contains("-private:", StringComparison.Ordinal) && (error.Contains("denied") || error.Contains("unauthorized") || error.Contains("403 Forbidden")))
            {
                Assert.Inconclusive($"{image} is private. Sign in to ghcr.io as its owner to run this. Docker said: {error.Trim()}");
            }

            await Task.Delay(TimeSpan.FromSeconds(5));
        }

        Assert.AreEqual(0, code, $"docker pull {image}: {error}");
    }

    /// <summary>Waits until the server answers its own client, as the reader.</summary>
    private static async Task WaitAsync(Pair pair, string container)
    {
        string database = DatabaseName(pair);
        string[] ask = pair.Engine switch
        {
            "postgres" => ["--env", $"PGPASSWORD={Password}", container, "psql", "-h", "localhost", "-U", "reader", "-d", database, "-c", "SELECT 1"],
            "mariadb" or "mysql" => ["--env", $"MYSQL_PWD={Password}", container, pair.Engine, "--protocol=TCP", "-h127.0.0.1", "-ureader", database, "-e", "SELECT 1"],
            "firebird" => [container, "sh", "-c", $"echo 'SELECT 1 FROM RDB$DATABASE;' | /opt/firebird/bin/isql -bail -q -user reader -password {Password} inet://localhost/{database}"],
            "oracle" => [container, "sh", "-c", $"printf 'WHENEVER SQLERROR EXIT FAILURE\\nSELECT 1 FROM dual;\\nEXIT\\n' | sqlplus -S -L reader/{Password}@//localhost/{database}"],
            _ => [container, "/opt/mssql-tools18/bin/sqlcmd", "-C", "-b", "-l", "2", "-S", "localhost", "-U", "reader", "-P", Password, "-d", database, "-Q", "SELECT 1"],
        };
        Stopwatch waited = Stopwatch.StartNew();
        while (true)
        {
            (int code, string output, string error) = await TryDockerAsync(["exec", .. ask]);
            if (code == 0)
            {
                return;
            }

            Assert.IsLessThan(180, waited.Elapsed.TotalSeconds, $"The server did not answer: {output}{error}");
            await Task.Delay(TimeSpan.FromSeconds(1));
        }
    }

    private static string DatabaseName(Pair pair)
    {
        // Oracle has one service, and every dataset is in it.
        if (pair.Engine == "oracle")
        {
            return "FREEPDB1";
        }

        string name = pair.Ontology switch
        {
            "airline" => "demo",
            "adventureworks" when pair.Engine == "sqlserver" => "AdventureWorks2022",
            "wideworldimporters" when pair.Engine == "sqlserver" => "WideWorldImporters",
            _ => pair.Ontology,
        };
        return pair.Engine == "firebird" ? $"/nest-data/{name}.fdb" : name;
    }

    private static string Connection(Pair pair, string port) => pair.Engine == "sqlserver"
        ? $"Server=127.0.0.1,{port};Database={DatabaseName(pair)};TrustServerCertificate=yes;UID=reader;PWD={Password}"
        : $"Host=127.0.0.1;Port={port};Database={DatabaseName(pair)};Username=reader;Password={Password}";

    private static async ValueTask StopAsync(string name, Slot slot)
    {
        using (slot)
        {
            // Killed, not asked to stop: nothing in it is kept. --rm then removes it.
            await TryDockerAsync(["kill", name]);
        }
    }

    private static async Task<string> DockerAsync(IReadOnlyList<string> arguments)
    {
        (int code, string output, string error) = await TryDockerAsync(arguments);
        Assert.AreEqual(0, code, $"docker {arguments[0]}: {error}");
        return output;
    }

    private static async Task<(int ExitCode, string Output, string Error)> TryDockerAsync(IReadOnlyList<string> arguments)
    {
        using Process process = Process.Start(new ProcessStartInfo("docker", arguments) { RedirectStandardOutput = true, RedirectStandardError = true })!;
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await output, await error);
    }

    private sealed record Server(int Port, int MemoryMb, string[] Command);
}
