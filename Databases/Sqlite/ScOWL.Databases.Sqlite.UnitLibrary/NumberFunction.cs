using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ScOWL.Databases.Sqlite;

/// <summary>
/// Teaches a connection to give no value for a word. SQLite keeps a word such as abc in a column of numbers. Its CAST and
/// its calculations make 0 of it, and it sorts every text after every number.
/// </summary>
internal static class NumberFunction
{
    internal const string Name = "scowl_number";

    internal static unsafe void AddTo(nint database)
    {
        const int Flags = NativeSqlite.Utf8 | NativeSqlite.AlwaysGivesTheSame;
        _ = NativeSqlite.sqlite3_create_function_v2(database, Name, 1, Flags, nint.Zero, &Keep, nint.Zero, nint.Zero, nint.Zero);
    }

    // Without an answer, SQLite gives NULL.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void Keep(nint context, int count, nint* values)
    {
        int type = NativeSqlite.sqlite3_value_type(values[0]);
        if (type is NativeSqlite.IntegerValue or NativeSqlite.RealValue || (type == NativeSqlite.TextValue && IsNumber(values[0])))
        {
            NativeSqlite.sqlite3_result_value(context, values[0]);
        }
    }

    // A part of a date, and a column without a type, can hold a number as a text.
    private static bool IsNumber(nint value)
    {
        nint start = NativeSqlite.sqlite3_value_text(value);
        return start != nint.Zero
            && double.TryParse(Marshal.PtrToStringUTF8(start, NativeSqlite.sqlite3_value_bytes(value)), NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
            && double.IsFinite(number);
    }
}
