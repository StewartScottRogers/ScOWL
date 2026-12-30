using System.Text.Json;

namespace ScOWL.Nest;

/// <summary>A question to a dataset, in SQL that every engine understands, whose one answer is known.</summary>
/// <param name="About">What is asked, in words.</param>
/// <param name="Sql">A query that returns one value.</param>
/// <param name="Answer">The value, as text.</param>
/// <param name="Engines">Where an engine needs another query or gives another value.</param>
public sealed record KnownAnswer(string About, string Sql, string Answer, IReadOnlyDictionary<string, EngineAnswer>? Engines = null);

/// <summary>What one engine is asked, or answers, where it cannot hold the data as it is.</summary>
/// <param name="Sql">The query, when the engine needs another one.</param>
/// <param name="Answer">The value, when the engine gives another one.</param>
public sealed record EngineAnswer(string? Sql = null, string? Answer = null);

/// <summary>A database backup that is downloaded instead of being kept in git.</summary>
/// <param name="Engine">The one engine that can load it.</param>
/// <param name="Database">The name of the database inside it.</param>
/// <param name="Url">Where it is downloaded from.</param>
/// <param name="Sha256">What the download must hash to.</param>
/// <param name="Files">For SQL Server: the logical files in the backup, and the file name each one gets.</param>
public sealed record DatasetBackup(string Engine, string Database, string Url, string Sha256, IReadOnlyDictionary<string, string>? Files = null);

/// <summary>Rows that are downloaded instead of being kept in git, in one file that every engine is loaded from.</summary>
/// <param name="Url">Where it is downloaded from.</param>
/// <param name="Sha256">What the download must hash to.</param>
/// <param name="CleanText">Whether to drop spaces at the end of a text, and take an empty text for a missing value. JSON only.</param>
/// <param name="Format">What the file is: "json", an object with a list of rows for each table, each row an object; or
/// "sql", a script whose INSERT statements hold the rows; or "csv-7z", a 7z file with a CSV file for each table.</param>
public sealed record DatasetDownload(string Url, string Sha256, bool CleanText = false, string Format = "json");

/// <summary>A column of a table.</summary>
/// <param name="Name">The name.</param>
/// <param name="Type">For our own datasets int, bool, date, datetime, text(n) or decimal(p,s); otherwise the engine's type.</param>
/// <param name="Nullable">Whether a value may be missing.</param>
public sealed record DatasetColumn(string Name, string Type, bool Nullable = false);

/// <summary>A link from one table to the key of another.</summary>
/// <param name="Columns">The columns that hold the link.</param>
/// <param name="Table">The table linked to.</param>
/// <param name="References">The columns linked to, in the same order.</param>
public sealed record DatasetForeignKey(IReadOnlyList<string> Columns, string Table, IReadOnlyList<string> References);

/// <summary>A table of a dataset.</summary>
/// <param name="Name">The name, with its schema in front where it has one.</param>
/// <param name="Rows">How many rows it holds.</param>
/// <param name="Columns">The columns, in order.</param>
/// <param name="PrimaryKey">The columns of the primary key.</param>
/// <param name="ForeignKeys">The links to other tables.</param>
/// <param name="RowsFile">The file in rows/ with the data, when its name is not the table's name.</param>
public sealed record DatasetTable(
    string Name,
    long Rows,
    IReadOnlyList<DatasetColumn> Columns,
    IReadOnlyList<string>? PrimaryKey = null,
    IReadOnlyList<DatasetForeignKey>? ForeignKeys = null,
    string? RowsFile = null);

/// <summary>What dataset.json says.</summary>
/// <param name="About">What the data is.</param>
/// <param name="Tests">What it is good for testing.</param>
/// <param name="Licence">What lets us publish it.</param>
/// <param name="Facts">Questions with known answers.</param>
/// <param name="Backup">The backup that holds the data, when it is not in rows/.</param>
/// <param name="Download">The file that holds the rows, when they are not in rows/.</param>
/// <param name="Differences">For an engine that cannot hold the data as it is: how it differs there, in words.</param>
public sealed record DatasetDescription(
    string About,
    string Tests,
    string Licence,
    IReadOnlyList<KnownAnswer> Facts,
    DatasetBackup? Backup = null,
    DatasetDownload? Download = null,
    IReadOnlyDictionary<string, string>? Differences = null);

/// <summary>A dataset: one folder in Datasets/.</summary>
/// <param name="Name">The folder's name.</param>
/// <param name="Folder">The folder's full path.</param>
/// <param name="Description">What dataset.json says.</param>
/// <param name="Tables">What tables.json says.</param>
public sealed record Dataset(string Name, string Folder, DatasetDescription Description, IReadOnlyList<DatasetTable> Tables)
{
    /// <summary>Gets the name of the database inside a server.</summary>
    public string DatabaseName => Description.Backup?.Database ?? Name;

    /// <summary>Tells whether an engine can load this dataset.</summary>
    /// <param name="engine">The engine's name.</param>
    /// <returns>True for every engine, or only for its own when the data is a backup.</returns>
    public bool FitsEngine(string engine) => Description.Backup is null || Description.Backup.Engine == engine;

    /// <summary>Gives the dataset as one engine holds it. Oracle allows no double quote in a name.</summary>
    /// <param name="engine">The engine's name.</param>
    /// <returns>The dataset with the engine's names and known answers.</returns>
    public Dataset For(string engine)
    {
        static string Name(string name) => name.Replace('"', '\'');
        IReadOnlyList<DatasetTable> tables = engine != "oracle" ? Tables :
        [
            .. Tables.Select(table => table with
            {
                Columns = [.. table.Columns.Select(column => column with { Name = Name(column.Name) })],
                PrimaryKey = table.PrimaryKey is { } key ? [.. key.Select(Name)] : null,
                ForeignKeys = table.ForeignKeys is { } links ? [.. links.Select(link => link with { Columns = [.. link.Columns.Select(Name)], References = [.. link.References.Select(Name)] })] : null,
            }),
        ];
        IReadOnlyList<KnownAnswer> facts =
        [
            .. Description.Facts.Select(fact => fact.Engines?.GetValueOrDefault(engine) is { } own
                ? new KnownAnswer(fact.About, own.Sql ?? fact.Sql, own.Answer ?? fact.Answer)
                : fact with { Engines = null }),
        ];
        return this with { Tables = tables, Description = Description with { Facts = facts } };
    }

    /// <summary>Reads the rows of every table.</summary>
    /// <param name="download">The downloaded file, for a dataset that has one.</param>
    /// <returns>The rows of each table by its name. Each row has its values in the order of the columns.</returns>
    public IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<JsonElement>>> ReadRows(string? download)
    {
        switch (download is null ? null : Description.Download?.Format)
        {
            case "sql":
                return SqlInserts.Read(File.ReadAllText(download!), Tables);
            case "csv-7z":
                return CsvArchive.Read(download!, Tables);
            default:
                break;
        }

        JsonElement? all = download is null ? null : NestJson.Read<JsonElement>(File.ReadAllText(download), download);
        return Tables.ToDictionary(table => table.Name, table => all is { } file ? PickRows(table, file.GetProperty(table.Name)) : ReadRowsFile(table));
    }

    private static IReadOnlyList<IReadOnlyList<JsonElement>> ReadRowsFile(string file) =>
        [.. File.ReadLines(file).Where(line => line.Length > 0).Select(line => NestJson.Read<IReadOnlyList<JsonElement>>(line, file))];

    private IReadOnlyList<IReadOnlyList<JsonElement>> ReadRowsFile(DatasetTable table) =>
        ReadRowsFile(Path.Combine(Folder, "rows", table.RowsFile ?? $"{table.Name}.jsonl"));

    private IReadOnlyList<IReadOnlyList<JsonElement>> PickRows(DatasetTable table, JsonElement rows) =>
        [.. rows.EnumerateArray().Select(row => (IReadOnlyList<JsonElement>)[.. table.Columns.Select(column => PickValue(row.GetProperty(column.Name)))])];

    // The default value is no JSON at all, which SqlDialect writes as NULL, just as it does null.
    private JsonElement PickValue(JsonElement value)
    {
        if (!Description.Download!.CleanText || value.ValueKind != JsonValueKind.String)
        {
            return value;
        }

        string text = value.GetString()!.TrimEnd(' ');
        return text.Length == 0 ? default : JsonSerializer.SerializeToElement(text);
    }
}
