using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace ScOWL.Nest;

/// <summary>Reads the zip that <c>scowl-nest export</c> writes, in the form in which the other engines hold the values.</summary>
public static class ExportRows
{
    private static string? Stored(string? value, DatasetColumn column, bool emptyIsMissing) =>
        emptyIsMissing && value?.Length == 0 ? (column.Nullable ? null : " ") : value;

    /// <summary>Gives a value of the export as it is loaded and compared.</summary>
    /// <param name="value">The text of the export. Null is a missing value.</param>
    /// <param name="type">The column's portable type.</param>
    /// <param name="digits">How many digits of a second the engine keeps.</param>
    /// <returns>1 or 0 for truth; a moment in UTC with those digits of a second; otherwise the text.</returns>
    public static string? Normalize(string? value, string type, int digits = 6) => value is null ? null : type switch
    {
        "bool" => value is "1" or "true" or "t" ? "1" : "0",
        "moment" => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal)
            .UtcDateTime.ToString($"yyyy-MM-dd HH:mm:ss.{new string('f', digits)}", CultureInfo.InvariantCulture),
        _ => value,
    };

    /// <summary>Reads one table's rows, as they are asked for.</summary>
    /// <param name="zip">The export.</param>
    /// <param name="table">A table of a dataset whose types are portable.</param>
    /// <param name="digits">How many digits of a second the engine keeps.</param>
    /// <param name="emptyIsMissing">Whether the engine takes empty text for a missing value. Where a value must be there, it is then a space.</param>
    /// <returns>The rows, with their values in the order of the columns.</returns>
    public static IEnumerable<IReadOnlyList<string?>> Read(ZipArchive zip, DatasetTable table, int digits = 6, bool emptyIsMissing = false)
    {
        ArgumentNullException.ThrowIfNull(zip);
        ArgumentNullException.ThrowIfNull(table);
        ZipArchiveEntry entry = zip.GetEntry($"{table.Name}.csv")
            ?? throw new NestException(NestExitCode.Failed, $"The export has no file for {table.Name}.", "Export it again.");
        using StreamReader csv = new(entry.Open(), Encoding.UTF8);

        // The first line names the columns, in the order of tables.json.
        foreach (IReadOnlyList<string?> row in RowFiles.Read(csv).Skip(1))
        {
            yield return row.Count == table.Columns.Count
                ? [.. row.Select((value, number) => Stored(Normalize(value, table.Columns[number].Type, digits), table.Columns[number], emptyIsMissing))]
                : throw new NestException(NestExitCode.Failed, $"A row of {table.Name} does not have {table.Columns.Count} values.", "Export it again.");
        }
    }
}
