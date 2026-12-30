using System.Runtime.InteropServices;

namespace ScOWL.Databases.Oracle;

/// <summary>
/// Makes Oracle's driver pass on every letter. It takes its character set from the environment variable NLS_LANG, and without
/// one it changes letters such as ä into others, without an error.
/// </summary>
internal static partial class DriverLanguage
{
    private const string Variable = "NLS_LANG";
    private const string EveryLetter = ".AL32UTF8";

    private static readonly Lazy<bool> IsSet = new(Set);

    /// <summary>Sets the variable for this process. It must happen before the driver is loaded.</summary>
    internal static void Prepare() => _ = IsSet.Value;

    /// <summary>Keeps the language of the messages, and replaces the character set.</summary>
    internal static string Complete(string? language) => $"{(language ?? string.Empty).Split('.')[0]}{EveryLetter}";

    private static bool Set()
    {
        string language = Complete(Environment.GetEnvironmentVariable(Variable));
        Environment.SetEnvironmentVariable(Variable, language);

        // Outside Windows, .NET keeps its changes to itself, and the driver would not see them.
        return OperatingSystem.IsWindows() || SetInProcess(Variable, language, 1) == 0;
    }

    [LibraryImport("libc", EntryPoint = "setenv", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int SetInProcess(string name, string value, int overwrite);
}
