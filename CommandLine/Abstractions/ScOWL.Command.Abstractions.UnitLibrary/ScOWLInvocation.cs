namespace ScOWL.Command.Abstractions;

/// <summary>
/// The arguments and standard streams of one run. The console host builds it from the process,
/// and the API host builds it from strings.
/// </summary>
/// <param name="Arguments">The command-line arguments.</param>
/// <param name="Input">Standard input.</param>
/// <param name="Output">Standard output: results only.</param>
/// <param name="Error">Standard error: diagnostics only.</param>
/// <param name="Cancellation">Cancels a long-running command.</param>
public sealed record ScOWLInvocation(
    IReadOnlyList<string> Arguments,
    TextReader Input,
    TextWriter Output,
    TextWriter Error,
    CancellationToken Cancellation);
