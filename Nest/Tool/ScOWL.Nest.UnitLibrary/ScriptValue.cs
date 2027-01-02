using System.Globalization;
using System.Text.Json;

namespace ScOWL.Nest;

/// <summary>A value of a file that writes everything as text.</summary>
internal static class ScriptValue
{
    /// <summary>Reads a value as what its column is.</summary>
    /// <param name="type">The column's type, as tables.json writes it.</param>
    /// <param name="text">The value's text.</param>
    /// <returns>A number, a truth or a text.</returns>
    public static JsonElement Read(string type, string text) => type.Split('(')[0] switch
    {
        "int" => JsonSerializer.SerializeToElement(long.Parse(text, CultureInfo.InvariantCulture)),
        "decimal" => JsonSerializer.SerializeToElement(decimal.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture)),
        "bool" => JsonSerializer.SerializeToElement(text == "1"),
        "date" => JsonSerializer.SerializeToElement(DateTime.Parse(text, CultureInfo.InvariantCulture).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        "datetime" => JsonSerializer.SerializeToElement(DateTime.Parse(text, CultureInfo.InvariantCulture).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)),
        _ => JsonSerializer.SerializeToElement(text),
    };
}
