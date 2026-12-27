using System.Globalization;

namespace ScOWL.Databases.Odbc;

/// <summary>The numbers ODBC gives to SQL's types, and what their texts become in .NET.</summary>
internal static class OdbcTypes
{
    internal const int LongestShortText = 4000;

    internal const short Decimal = 3;
    internal const short Double = 8;
    internal const short BigInteger = -5;
    internal const short Bit = -7;
    internal const short UnicodeText = -9;
    internal const short LongUnicodeText = -10;

    private const short Numeric = 2;
    private const short Integer = 4;
    private const short SmallInteger = 5;
    private const short TinyInteger = -6;
    private const short Float = 6;
    private const short Real = 7;
    private const short Date = 91;
    private const short Timestamp = 93;
    private const short FixedBinary = -2;
    private const short VariableBinary = -3;
    private const short LongBinary = -4;

    internal static bool IsBinary(short dataType) => dataType is FixedBinary or VariableBinary or LongBinary;

    internal static bool IsRealNumber(short dataType) => dataType is Float or Real or Double;

    /// <summary>Converts a value that the driver wrote as text. A value .NET cannot hold stays a text.</summary>
    internal static object Convert(string text, short dataType) => dataType switch
    {
        Bit => text == "1",
        Integer or SmallInteger or TinyInteger or BigInteger => long.Parse(text, CultureInfo.InvariantCulture),
        Decimal or Numeric when decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal exact) => exact,
        Date when DateOnly.TryParse(text, CultureInfo.InvariantCulture, out DateOnly date) => date,
        Timestamp when DateTime.TryParse(text, CultureInfo.InvariantCulture, out DateTime moment) => moment,
        _ => text,
    };
}
