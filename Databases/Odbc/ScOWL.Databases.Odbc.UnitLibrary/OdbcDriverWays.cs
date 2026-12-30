namespace ScOWL.Databases.Odbc;

/// <summary>What a driver does in a way of its own.</summary>
/// <param name="HasLongRealNumbers">
/// Whether real numbers with more digits than a double are decimals. Oracle's driver calls every calculated number real, and
/// a double would cut most of them short.
/// </param>
/// <param name="HasTextsInUtf8">
/// Whether to read texts in UTF-8. In UTF-16, Oracle's driver counts a letter such as an emoji as one place, though it takes
/// two, and then cuts the end off a long text without an error.
/// </param>
public sealed record OdbcDriverWays(bool HasLongRealNumbers = false, bool HasTextsInUtf8 = false);
