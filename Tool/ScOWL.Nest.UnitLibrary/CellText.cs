using System.Globalization;
using System.Text.Json;

namespace ScOWL.Nest;

/// <summary>Writes a value of our datasets in one way, whether a file holds it or a driver gave it.</summary>
public static class CellText
{
    private const string Moment = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF";

    /// <summary>Writes a value of a row file or of a download.</summary>
    /// <param name="value">The value. Null and no JSON at all are both a missing value.</param>
    /// <param name="type">The column's type.</param>
    /// <param name="approximate">Whether the engine keeps a decimal as a floating point number, as SQLite does.</param>
    /// <returns>The text, or null for a missing value.</returns>
    public static string? Of(JsonElement value, string type, bool approximate = false) => value.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.Number => Of((object)value.GetDecimal(), type, approximate),
        JsonValueKind.True => Of((object)true, type, approximate),
        JsonValueKind.False => Of((object)false, type, approximate),
        _ => Of((object)value.GetString()!, type, approximate),
    };

    /// <summary>Writes a value that a driver gave.</summary>
    /// <param name="value">The value.</param>
    /// <param name="type">The column's type, as tables.json writes it.</param>
    /// <param name="approximate">Whether the engine keeps a decimal as a floating point number.</param>
    /// <returns>The text, or null for a missing value.</returns>
    public static string? Of(object? value, string type, bool approximate = false)
    {
        if (value is null or DBNull)
        {
            return null;
        }

        CultureInfo invariant = CultureInfo.InvariantCulture;
        switch (type.Split('(')[0])
        {
            case "int":
            case "bigint":
                return Convert.ToDecimal(value, invariant).ToString("0.############################", invariant);
            case "bool":
                return value is "1" || (value is not "0" && Convert.ToBoolean(value, invariant)) ? "1" : "0";
            case "decimal":
                decimal number = Convert.ToDecimal(value, invariant);

                // Through a double and back, so that both sides have lost the same digits.
                return (approximate ? (decimal)(double)number : number).ToString("0.############################", invariant);
            case "date":
            case "datetime":
            case "moment":
                DateTime moment = value switch
                {
                    DateTime given => given,
                    DateOnly given => given.ToDateTime(TimeOnly.MinValue),
                    _ => DateTime.Parse(Convert.ToString(value, invariant)!, invariant),
                };
                return moment.ToString(Moment, invariant);
            default:
                return Convert.ToString(value, invariant);
        }
    }
}
