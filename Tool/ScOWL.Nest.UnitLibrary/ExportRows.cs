using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace ScOWL.Nest;

/// <summary>Reads the zip that <c>scowl-nest export</c> writes, in the form in which the other engines hold the values.</summary>
public static class ExportRows
{
    /// <summary>Gives a value of the export as it is loaded and compared.</summary>
    /// <param name="value">The text of the export. Null is a missing value.</param>
    /// <param name="type">The column's portable type.</param>
    /// <returns>1 or 0 for truth; a moment in UTC with at most 6 digits of a second; otherwise the text.</returns>
    public static string? Normalize(string? value, string type) => value is null ? null : type switch
    {
        "bool" => value is "1" or "true" or "t" ? "1" : "0",
        "datetime" => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal)
            .UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture),
        _ => value,
    };

    /// <summary>Reads one table's rows, as they are asked for.</summary>
    /// <param name="zip">The export.</param>
    /// <param name="table">A table of a dataset whose types are portable.</param>
    /// <returns>The rows, with their values in the order of the columns.</returns>
    public static IEnumerable<IReadOnlyList<string?>> Read(ZipArchive zip, DatasetTable table)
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
                ? [.. row.Select((value, number) => Normalize(value, table.Columns[number].Type))]
                : throw new NestException(NestExitCode.Failed, $"A row of {table.Name} does not have {table.Columns.Count} values.", "Export it again.");
        }
    }
}
