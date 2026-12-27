namespace ScOWL.Command.Abstractions;

/// <summary>The exit codes ScOWL returns.</summary>
public static class ScOWLExitCodes
{
    /// <summary>The command succeeded.</summary>
    public const int Success = 0;

    /// <summary>The command line was understood, but the work could not be done or found a problem.</summary>
    public const int Failure = 1;

    /// <summary>The command line was not understood.</summary>
    public const int UsageError = 2;
}
