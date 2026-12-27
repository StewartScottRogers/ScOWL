using System.Diagnostics;
using System.Text;

namespace ScOWL.Nest;

/// <summary>What a command printed.</summary>
/// <param name="ExitCode">Its exit code.</param>
/// <param name="Output">Its standard output, without the last line end.</param>
/// <param name="Error">Its standard error.</param>
public sealed record CommandOutcome(int ExitCode, string Output, string Error);

/// <summary>Runs the docker command.</summary>
public static class Docker
{
    /// <summary>The label on every container of this program. Nothing without it is ever touched.</summary>
    public const string Label = "scowl-nest.set";

    /// <summary>The label with the memory a container may use, in MB.</summary>
    public const string MemoryLabel = "scowl-nest.memory";

    /// <summary>Runs docker, and reports a failure as an error.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The standard output.</returns>
    public static async Task<string> RunAsync(params IEnumerable<string> arguments)
    {
        CommandOutcome outcome = await TryAsync(arguments).ConfigureAwait(false);
        return outcome.ExitCode == 0
            ? outcome.Output
            : throw new NestException(NestExitCode.Failed, $"docker failed: {LastLines(outcome.Error)}", "Read the error. Then try the command again.");
    }

    /// <summary>Runs docker, and leaves it to the caller what a failure means.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>What it printed.</returns>
    public static async Task<CommandOutcome> TryAsync(params IEnumerable<string> arguments)
    {
        ProcessStartInfo start = new("docker", arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        CommandOutcome outcome;
        try
        {
            using Process process = Process.Start(start)!;
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            Task<string> error = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync().ConfigureAwait(false);
            outcome = new CommandOutcome(process.ExitCode, (await output.ConfigureAwait(false)).TrimEnd('\r', '\n'), await error.ConfigureAwait(false));
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new NestException(NestExitCode.NoDocker, "Docker is not installed.", "Install Docker, or use a sqlite/ database, which needs none.");
        }

        return outcome.ExitCode != 0 && IsNotRunning(outcome.Error)
            ? throw new NestException(NestExitCode.NoDocker, "Docker is not running.", "Start Docker, or use a sqlite/ database, which needs none.")
            : outcome;
    }

    /// <summary>Adds up the memory of every database that runs in a container now, whoever started it.</summary>
    /// <returns>The memory in MB.</returns>
    public static async Task<int> ReadMemoryInUseAsync()
    {
        string labels = await RunAsync("ps", "--filter", $"label={Label}", "--format", $"{{{{.Label \"{MemoryLabel}\"}}}}").ConfigureAwait(false);
        return labels.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Sum(int.Parse);
    }

    private static bool IsNotRunning(string error) =>
        error.Contains("Cannot connect to the Docker daemon", StringComparison.OrdinalIgnoreCase)
        || error.Contains("failed to connect to the docker API", StringComparison.OrdinalIgnoreCase)
        || error.Contains("error during connect", StringComparison.OrdinalIgnoreCase);

    private static string LastLines(string text) => string.Join('\n', text.Trim().Split('\n').TakeLast(15));
}
