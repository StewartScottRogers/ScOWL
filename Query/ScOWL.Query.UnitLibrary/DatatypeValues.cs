using System.Globalization;
using System.Text.RegularExpressions;
using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>Writes a database value as a value of the datatype that the ontology files give its column.</summary>
internal static partial class DatatypeValues
{
    private const string Xsd = "http://www.w3.org/2001/XMLSchema#";
    private const string Zone = @"(Z|[+-]\d{2}:\d{2})?";
    private const string Day = @"-?\d{4,}-(0[1-9]|1[0-2])-(0[1-9]|[12]\d|3[01])";
    private const string Time = @"([01]\d|2[0-3]):[0-5]\d:[0-5]\d(\.\d+)?";

    /// <summary>
    /// Gives the text of a value as the datatype writes it, or null when the value is none of that datatype. A value is
    /// only written in another way, never changed. A datatype that ScOWL does not know takes every value.
    /// </summary>
    /// <param name="value">The value from the database.</param>
    /// <param name="datatype">The IRI of the datatype.</param>
    internal static string? Write(object value, string datatype)
    {
        (string text, string own) = TermShape.Write(value);
        if (own == datatype)
        {
            return text;
        }

        // XML Schema takes no notice of spaces around these values, and a CHAR column pads with them.
        string trimmed = text.Trim();
        return datatype switch
        {
            Vocabulary.XsdBoolean => trimmed switch
            {
                "true" or "1" => value is string ? trimmed : "true",
                "false" or "0" => value is string ? trimmed : "false",
                _ => null,
            },
            Vocabulary.XsdDateTime => Match(DateTimeText(), value is string ? WithT(trimmed) : trimmed),
            Xsd + "date" => value is DateTime { TimeOfDay.Ticks: 0 } moment
                ? moment.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : Match(DateText(), trimmed),
            Xsd + "time" => Match(TimeText(), trimmed),
            _ => NumberDatatypes.GeneralOf(datatype) switch
            {
                Vocabulary.XsdInteger => value is bool truth ? (truth ? "1" : "0") : Match(IntegerText(), Plain(value, trimmed)),
                Vocabulary.XsdDecimal => value is bool truth ? (truth ? "1" : "0") : Match(DecimalText(), Plain(value, trimmed)),
                Vocabulary.XsdDouble => value is bool ? null : Match(DoubleText(), trimmed),
                _ => text,
            },
        };
    }

    // A double writes a large or a small number with an exponent, which only xsd:double reads.
    private static string Plain(object value, string text) =>
        value is double real && decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal exact) && (exact != 0 || real == 0)
            ? TermShape.Write(exact).Text
            : text;

    // SQL writes a space where XML Schema writes a T.
    private static string WithT(string text) => text.Length > 10 && text[10] == ' ' ? string.Concat(text.AsSpan(0, 10), "T", text.AsSpan(11)) : text;

    private static string? Match(Regex form, string text) => form.IsMatch(text) ? text : null;

    [GeneratedRegex("^[+-]?[0-9]+$")]
    private static partial Regex IntegerText();

    [GeneratedRegex(@"^[+-]?([0-9]+(\.[0-9]*)?|\.[0-9]+)$")]
    private static partial Regex DecimalText();

    [GeneratedRegex(@"^([+-]?([0-9]+(\.[0-9]*)?|\.[0-9]+)([eE][+-]?[0-9]+)?|[+-]?INF|NaN)$")]
    private static partial Regex DoubleText();

    [GeneratedRegex("^" + Day + "T" + Time + Zone + "$")]
    private static partial Regex DateTimeText();

    [GeneratedRegex("^" + Day + Zone + "$")]
    private static partial Regex DateText();

    [GeneratedRegex("^" + Time + Zone + "$")]
    private static partial Regex TimeText();
}
