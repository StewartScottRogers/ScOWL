namespace ScOWL.Nest;

/// <summary>What the exit code tells the agent that ran the command.</summary>
public enum NestExitCode
{
    /// <summary>The command did what was asked.</summary>
    Done = 0,

    /// <summary>The work could not be done.</summary>
    Failed = 1,

    /// <summary>The command line was not understood.</summary>
    NotUnderstood = 2,

    /// <summary>The database has to be prepared on this computer first.</summary>
    NotPrepared = 3,

    /// <summary>The databases that are running leave too little memory.</summary>
    NoMemoryLeft = 4,

    /// <summary>Docker is missing or not running.</summary>
    NoDocker = 5,

    /// <summary>The disk has too little room to prepare the database.</summary>
    NoDiskLeft = 6,
}

/// <summary>An error that says what is wrong and what to do next.</summary>
/// <param name="exitCode">The exit code of the command.</param>
/// <param name="message">What is wrong.</param>
/// <param name="next">What to do next: a command where there is one.</param>
public sealed class NestException(NestExitCode exitCode, string message, string next) : Exception(message)
{
    /// <summary>Gets the exit code of the command.</summary>
    public NestExitCode ExitCode { get; } = exitCode;

    /// <summary>Gets what to do next.</summary>
    public string Next { get; } = next;
}
