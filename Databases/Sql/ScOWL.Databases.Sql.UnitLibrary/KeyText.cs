using System.Globalization;

namespace ScOWL.Databases.Sql;

/// <summary>Knows how ScOWL writes a number or a GUID into an IRI. "01" is not how 1 is written, so an IRI that ends in 01 is not the IRI of number 1.</summary>
public static class KeyText
{
    /// <summary>Tells whether a text is a whole number, written as ScOWL writes one.</summary>
    /// <param name="text">The text.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsWholeNumber(string text) =>
        long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long number)
        && number.ToString(CultureInfo.InvariantCulture) == text;

    /// <summary>Tells whether a text is a number, with or without a fraction, written as ScOWL writes one.</summary>
    /// <param name="text">The text.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsNumber(string text)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        bool isExact = decimal.TryParse(text, NumberStyles.Float, culture, out decimal exact) && exact.ToString("0.############################", culture) == text;
        return isExact || (double.TryParse(text, NumberStyles.Float, culture, out double real) && double.IsFinite(real) && real.ToString("R", culture) == text);
    }

    /// <summary>Tells whether a text is a GUID. Its letters are all capitals or all small, as the database itself writes them.</summary>
    /// <param name="text">The text.</param>
    /// <param name="isUpper">Whether the database writes capitals.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsGuid(string text, bool isUpper) =>
        Guid.TryParseExact(text, "D", out Guid guid) && (isUpper ? guid.ToString("D").ToUpperInvariant() : guid.ToString("D")) == text;
}
