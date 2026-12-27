using System.Globalization;

namespace ScOWL.Databases.PostgreSql;

/// <summary>Turns PostgreSQL's text for a value into the .NET value that ScOWL uses.</summary>
internal static class ColumnValues
{
    // The numbers that PostgreSQL gives its own types. They are the same in every database.
    private const int Boolean = 16;
    private const int Bytes = 17;
    private const int Int8 = 20;
    private const int Int2 = 21;
    private const int Int4 = 23;
    private const int ObjectNumber = 26;
    private const int Float4 = 700;
    private const int Float8 = 701;
    private const int Money = 790;
    private const int Date = 1082;
    private const int Timestamp = 1114;
    private const int TimestampWithZone = 1184;
    private const int Numeric = 1700;

    /// <summary>Reads a value. Whatever .NET cannot hold, such as the date "infinity", stays a text.</summary>
    internal static object Read(int type, string text)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        return type switch
        {
            Int2 or Int4 or Int8 or ObjectNumber => long.Parse(text, culture),
            Boolean => text == "t",
            Numeric when decimal.TryParse(text, NumberStyles.Float, culture, out decimal exact) => exact,
            Numeric or Float4 or Float8 => double.Parse(text, culture),
            Money => decimal.Parse(text.Replace("$", string.Empty, StringComparison.Ordinal), NumberStyles.Number, culture),
            Date when DateOnly.TryParseExact(text, "yyyy-MM-dd", culture, DateTimeStyles.None, out DateOnly date) => date,
            Timestamp when TryReadMoment(text, out DateTime moment) => moment,

            // ScOWL asked for UTC, so the zone is always +00.
            TimestampWithZone when TryReadMoment(text.Replace("+00", string.Empty, StringComparison.Ordinal), out DateTime moment) => DateTime.SpecifyKind(moment, DateTimeKind.Utc),
            Bytes => Convert.FromHexString(text.AsSpan(@"\x".Length)),
            _ => text,
        };
    }

    private static bool TryReadMoment(string text, out DateTime moment) =>
        DateTime.TryParseExact(text, "yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture, DateTimeStyles.None, out moment);
}
