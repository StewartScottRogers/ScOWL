namespace ScOWL.Query;

/// <summary>
/// The names of the variables that ScOWL adds to a question itself. Each has a space, which nobody can write, so it is
/// never the name of another variable. No answer and no message shows one.
/// </summary>
internal static class OwnNames
{
    internal static string OfValue(int number) => $"value {number}";

    internal static string OfPath(int number) => $"path {number}";

    internal static bool IsWritten(string name) => !name.Contains(' ');
}
