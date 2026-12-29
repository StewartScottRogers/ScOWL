using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ScOWL.Databases.Sqlite;

/// <summary>Teaches a connection to round as SPARQL does: of two whole numbers that are equally near, to the larger one.</summary>
internal static class RoundingFunction
{
    internal const string Name = "scowl_round";

    internal static unsafe void AddTo(nint database)
    {
        const int Flags = NativeSqlite.Utf8 | NativeSqlite.AlwaysGivesTheSame;
        _ = NativeSqlite.sqlite3_create_function_v2(database, Name, 1, Flags, nint.Zero, &Round, nint.Zero, nint.Zero, nint.Zero);
    }

    // Without an answer, SQLite gives NULL.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void Round(nint context, int count, nint* values)
    {
        if (NativeSqlite.sqlite3_value_type(values[0]) == NativeSqlite.NullValue)
        {
            return;
        }

        double number = NativeSqlite.sqlite3_value_double(values[0]);
        double below = Math.Floor(number);
        NativeSqlite.sqlite3_result_double(context, below + (number - below >= 0.5 ? 1 : 0));
    }
}
