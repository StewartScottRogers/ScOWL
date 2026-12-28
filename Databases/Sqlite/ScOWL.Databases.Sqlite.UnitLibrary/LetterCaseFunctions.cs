using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace ScOWL.Databases.Sqlite;

/// <summary>Teaches a connection to change the case of every letter, not only of A to Z.</summary>
internal static class LetterCaseFunctions
{
    internal const string Lower = "scowl_lower";
    internal const string Upper = "scowl_upper";

    internal static unsafe void AddTo(nint database)
    {
        const int Flags = NativeSqlite.Utf8 | NativeSqlite.AlwaysGivesTheSame;
        _ = NativeSqlite.sqlite3_create_function_v2(database, Lower, 1, Flags, nint.Zero, &WriteLower, nint.Zero, nint.Zero, nint.Zero);
        _ = NativeSqlite.sqlite3_create_function_v2(database, Upper, 1, Flags, nint.Zero, &WriteUpper, nint.Zero, nint.Zero, nint.Zero);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void WriteLower(nint context, int count, nint* values) => Answer(context, ReadText(values[0])?.ToLowerInvariant());

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void WriteUpper(nint context, int count, nint* values) => Answer(context, ReadText(values[0])?.ToUpperInvariant());

    private static string? ReadText(nint value)
    {
        nint start = NativeSqlite.sqlite3_value_text(value);
        return start == nint.Zero ? null : Marshal.PtrToStringUTF8(start, NativeSqlite.sqlite3_value_bytes(value));
    }

    // Without an answer, SQLite gives NULL.
    private static void Answer(nint context, string? text)
    {
        if (text is null)
        {
            return;
        }

        byte[] bytes = Encoding.UTF8.GetBytes(text);
        NativeSqlite.sqlite3_result_text(context, bytes.Length == 0 ? [0] : bytes, bytes.Length, NativeSqlite.CopyIt);
    }
}
