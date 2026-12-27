namespace ScOWL.Api;

/// <summary>The outcome of one ScOWL command line run in-process.</summary>
/// <param name="ExitCode">The exit code.</param>
/// <param name="StandardOutput">Everything written to standard output.</param>
/// <param name="StandardError">Everything written to standard error.</param>
public sealed record ScOWLResult(int ExitCode, string StandardOutput, string StandardError);
