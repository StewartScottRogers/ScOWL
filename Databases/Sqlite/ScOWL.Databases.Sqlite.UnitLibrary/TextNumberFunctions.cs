using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace ScOWL.Databases.Sqlite;

/// <summary>
/// Teaches a connection to read a number from a text. SQLite's own CAST makes 0 of a text that is none, and reads the start
/// of one such as 7b.
/// </summary>
internal static partial class TextNumberFunctions
{
    internal const string Whole = "scowl_integer";
    internal const string Exact = "scowl_decimal";

    // SQLite keeps an exact number as a floating-point one, which gives back any number of up to this many digits.
    private const int MostExactDigits = 15;

    internal static unsafe void AddTo(nint database)
    {
        const int Flags = NativeSqlite.Utf8 | NativeSqlite.AlwaysGivesTheSame;
        _ = NativeSqlite.sqlite3_create_function_v2(database, Whole, 1, Flags, nint.Zero, &ReadWhole, nint.Zero, nint.Zero, nint.Zero);
        _ = NativeSqlite.sqlite3_create_function_v2(database, Exact, 1, Flags, nint.Zero, &ReadExact, nint.Zero, nint.Zero, nint.Zero);
    }

    // Without an answer, SQLite gives NULL.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void ReadWhole(nint context, int count, nint* values)
    {
        if (ReadText(values[0]) is string text && WholePattern().IsMatch(text))
        {
            NativeSqlite.sqlite3_result_int64(context, long.Parse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void ReadExact(nint context, int count, nint* values)
    {
        if (ReadText(values[0]) is string text && ExactPattern().IsMatch(text) && CountDigits(text) <= MostExactDigits)
        {
            NativeSqlite.sqlite3_result_double(context, double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture));
        }
    }

    // Zeros at the start, and at the end of a fraction, say nothing about how exact a number must be.
    private static int CountDigits(string text)
    {
        string digits = text.Contains('.', StringComparison.Ordinal) ? text.TrimEnd('0') : text;
        return digits.TrimStart('+', '-', '0', '.').Count(char.IsAsciiDigit);
    }

    private static string? ReadText(nint value)
    {
        nint start = NativeSqlite.sqlite3_value_text(value);
        return start == nint.Zero ? null : Marshal.PtrToStringUTF8(start, NativeSqlite.sqlite3_value_bytes(value)).Trim(' ', '\t', '\r', '\n');
    }

    [GeneratedRegex(@"\A[+-]?[0-9]{1,18}\z")]
    private static partial Regex WholePattern();

    [GeneratedRegex(@"\A[+-]?([0-9]{1,18}(\.[0-9]{0,10})?|\.[0-9]{1,10})\z")]
    private static partial Regex ExactPattern();
}
