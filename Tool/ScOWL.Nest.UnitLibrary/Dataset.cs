namespace ScOWL.Nest;

/// <summary>A question to a dataset, in SQL that every engine understands, whose one answer is known.</summary>
/// <param name="About">What is asked, in words.</param>
/// <param name="Sql">A query that returns one value.</param>
/// <param name="Answer">The value, as text.</param>
public sealed record KnownAnswer(string About, string Sql, string Answer);

/// <summary>A database backup that is downloaded instead of being kept in git.</summary>
/// <param name="Engine">The one engine that can load it.</param>
/// <param name="Database">The name of the database inside it.</param>
/// <param name="Url">Where it is downloaded from.</param>
/// <param name="Sha256">What the download must hash to.</param>
/// <param name="Files">The logical files in the backup, and the file name each one gets.</param>
public sealed record DatasetBackup(string Engine, string Database, string Url, string Sha256, IReadOnlyDictionary<string, string> Files);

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
/// <param name="Backup">Where the data comes from, when it is not in rows/.</param>
public sealed record DatasetDescription(string About, string Tests, string Licence, IReadOnlyList<KnownAnswer> Facts, DatasetBackup? Backup = null);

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

    /// <summary>Reads the rows of a table from its text file.</summary>
    /// <param name="table">A table of this dataset.</param>
    /// <returns>One JSON array for each row.</returns>
    public IReadOnlyList<System.Text.Json.JsonElement> ReadRows(DatasetTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        string file = Path.Combine(Folder, "rows", table.RowsFile ?? $"{table.Name}.jsonl");
        return [.. File.ReadLines(file).Where(line => line.Length > 0).Select(line => NestJson.Read<System.Text.Json.JsonElement>(line, file))];
    }
}
