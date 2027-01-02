using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ScOWL.Nest;

/// <summary>Writes the SQL that creates and fills our own datasets, in one engine's words.</summary>
/// <param name="types">The engine's name for int, bool, date, datetime, text and decimal.</param>
/// <param name="textPrefix">What stands in front of a text value.</param>
/// <param name="quote">Puts a name in quotes.</param>
/// <param name="yes">What is written for true.</param>
/// <param name="no">What is written for false.</param>
/// <param name="parentsFirst">Whether a row that links to its own table must be inserted after the row it links to, by itself.</param>
/// <param name="rowsPerInsert">How many rows one INSERT holds.</param>
/// <param name="writesNull">Whether a column that may be missing says NULL, which not every engine takes.</param>
/// <param name="momentSeparator">What stands between the date and the time of a datetime value.</param>
/// <param name="schemas">Whether a dot in a table's name separates a schema. Without, it is part of the name.</param>
public sealed partial class SqlDialect(IReadOnlyDictionary<string, string> types, string textPrefix, Func<string, string> quote, string yes = "1", string no = "0", bool parentsFirst = false, int rowsPerInsert = 500, bool writesNull = true, string momentSeparator = "T", bool schemas = true)
{
    /// <summary>Gets the SQL of SQL Server.</summary>
    public static SqlDialect SqlServer { get; } = new(
        new Dictionary<string, string> { ["int"] = "int", ["bigint"] = "bigint", ["moment"] = "datetime2(6)", ["longtext"] = "nvarchar(max)", ["bool"] = "bit", ["date"] = "date", ["datetime"] = "datetime2(0)", ["text"] = "nvarchar", ["decimal"] = "decimal" },
        "N",
        name => $"[{name.Replace("]", "]]", StringComparison.Ordinal)}]");

    /// <summary>Gets the SQL of SQLite, which has no types for dates and truth: they are text, and 0 or 1.</summary>
    public static SqlDialect Sqlite { get; } = new(
        new Dictionary<string, string> { ["int"] = "INTEGER", ["bigint"] = "BIGINT", ["bool"] = "BOOLEAN", ["date"] = "DATE", ["datetime"] = "DATETIME", ["text"] = "VARCHAR", ["moment"] = "DATETIME", ["decimal"] = "DECIMAL" },
        string.Empty,
        QuoteWithQuotes,
        schemas: false);

    /// <summary>Gets the SQL of DuckDB.</summary>
    public static SqlDialect DuckDb { get; } = new(
        new Dictionary<string, string> { ["int"] = "INTEGER", ["bigint"] = "BIGINT", ["bool"] = "BOOLEAN", ["date"] = "DATE", ["datetime"] = "TIMESTAMP", ["text"] = "VARCHAR", ["moment"] = "TIMESTAMP", ["decimal"] = "DECIMAL" },
        string.Empty,
        QuoteWithQuotes,
        "TRUE",
        "FALSE",
        parentsFirst: true);

    /// <summary>Gets the SQL of MariaDB and MySQL, set up to take names in double quotes and text without backslash escapes.</summary>
    public static SqlDialect MySql { get; } = new(
        new Dictionary<string, string> { ["int"] = "INT", ["bigint"] = "BIGINT", ["moment"] = "DATETIME(6)", ["longtext"] = "LONGTEXT", ["bool"] = "BOOLEAN", ["date"] = "DATE", ["datetime"] = "DATETIME", ["text"] = "VARCHAR", ["decimal"] = "DECIMAL" },
        string.Empty,
        QuoteWithQuotes,
        "TRUE",
        "FALSE");

    /// <summary>Gets the SQL of Firebird, which takes one row in an INSERT.</summary>
    public static SqlDialect Firebird { get; } = new(
        new Dictionary<string, string> { ["int"] = "INTEGER", ["bigint"] = "BIGINT", ["moment"] = "TIMESTAMP", ["longtext"] = "BLOB SUB_TYPE TEXT", ["bool"] = "BOOLEAN", ["date"] = "DATE", ["datetime"] = "TIMESTAMP", ["text"] = "VARCHAR", ["decimal"] = "DECIMAL" },
        string.Empty,
        QuoteWithQuotes,
        "TRUE",
        "FALSE",
        parentsFirst: true,
        rowsPerInsert: 1,
        writesNull: false,
        momentSeparator: " ",
        schemas: false);

    /// <summary>Gets the SQL of Oracle.</summary>
    public static SqlDialect Oracle { get; } = new(
        new Dictionary<string, string> { ["int"] = "NUMBER(10)", ["bigint"] = "NUMBER(19)", ["moment"] = "TIMESTAMP(6)", ["longtext"] = "CLOB", ["bool"] = "BOOLEAN", ["date"] = "DATE", ["datetime"] = "TIMESTAMP(0)", ["text"] = "VARCHAR2", ["decimal"] = "NUMBER" },
        string.Empty,
        QuoteWithQuotes,
        "TRUE",
        "FALSE",
        schemas: false);

    /// <summary>Gets the SQL of PostgreSQL.</summary>
    public static SqlDialect Postgres { get; } = new(
        new Dictionary<string, string> { ["int"] = "integer", ["bigint"] = "bigint", ["bool"] = "boolean", ["date"] = "date", ["datetime"] = "timestamp(0)", ["text"] = "varchar", ["moment"] = "timestamp(6)", ["decimal"] = "numeric" },
        string.Empty,
        QuoteWithQuotes,
        "TRUE",
        "FALSE");

    /// <summary>Gets whether a dot in a table's name separates a schema.</summary>
    public bool HasSchemas => schemas;

    /// <summary>Puts a name in quotes. A schema in front, as in Sales.Customer, is quoted by itself.</summary>
    /// <param name="table">A table of a dataset.</param>
    /// <returns>The quoted name.</returns>
    public string QuoteTable(string table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return schemas ? string.Join('.', table.Split('.').Select(quote)) : quote(table);
    }

    /// <summary>Puts a column's name in quotes.</summary>
    /// <param name="column">A column of a dataset.</param>
    /// <returns>The quoted name.</returns>
    public string QuoteColumn(string column) => quote(column);

    /// <summary>Writes the statements that create and fill a dataset, a table before those that link to it.</summary>
    /// <param name="dataset">A dataset whose rows are not in a backup.</param>
    /// <param name="rows">The rows of each table. Without them, the tables stay empty.</param>
    /// <returns>The statements, in order.</returns>
    public IEnumerable<string> WriteStatements(Dataset dataset, IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<JsonElement>>>? rows)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        foreach (DatasetTable table in dataset.Tables)
        {
            yield return WriteCreate(table);
            bool oneByOne = parentsFirst && LinksToItself(table).Any();
            IEnumerable<IReadOnlyList<JsonElement>> ordered = rows is null ? [] : oneByOne ? PutParentsFirst(table, rows[table.Name]) : rows[table.Name];
            foreach (IReadOnlyList<JsonElement>[] some in ordered.Chunk(oneByOne ? 1 : rowsPerInsert))
            {
                yield return $"INSERT INTO {QuoteTable(table.Name)} VALUES\n{string.Join(",\n", some.Select(row => $"({string.Join(", ", WriteRow(table, row))})"))}";
            }
        }
    }

    private static IEnumerable<DatasetForeignKey> LinksToItself(DatasetTable table) => (table.ForeignKeys ?? []).Where(link => link.Table == table.Name);

    // A row is written once every row of the same table that it links to has been.
    private static List<IReadOnlyList<JsonElement>> PutParentsFirst(DatasetTable table, IReadOnlyList<IReadOnlyList<JsonElement>> rows)
    {
        List<string> names = [.. table.Columns.Select(column => column.Name)];
        string? Key(IReadOnlyList<JsonElement> row, IReadOnlyList<string> columns)
        {
            JsonElement[] values = [.. columns.Select(column => row[names.IndexOf(column)])];
            return values.Any(value => value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) ? null : string.Join('\u001f', values.Select(value => value.ToString()));
        }

        DatasetForeignKey[] links = [.. LinksToItself(table)];
        HashSet<string>[] written = [.. links.Select(_ => new HashSet<string>())];
        List<IReadOnlyList<JsonElement>> ordered = [];
        List<IReadOnlyList<JsonElement>> waiting = [.. rows];
        while (waiting.Count > 0)
        {
            int before = ordered.Count;
            foreach (IReadOnlyList<JsonElement> row in waiting.ToList())
            {
                // A row may also link to itself.
                if (links.Select((link, number) => Key(row, link.Columns) is not { } wanted || written[number].Contains(wanted) || wanted == Key(row, link.References)).All(ready => ready))
                {
                    ordered.Add(row);
                    waiting.Remove(row);
                    for (int number = 0; number < links.Length; number++)
                    {
                        written[number].Add(Key(row, links[number].References)!);
                    }
                }
            }

            if (ordered.Count == before)
            {
                throw new NestException(NestExitCode.Failed, $"Rows of {table.Name} link to each other in a circle, or to a row that is not there.", "Correct its rows.");
            }
        }

        return ordered;
    }

    private static string QuoteWithQuotes(string name) => $"\"{name.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    internal string WriteCreate(DatasetTable table)
    {
        StringBuilder sql = new($"CREATE TABLE {QuoteTable(table.Name)} (");
        sql.AppendJoin(", ", table.Columns.Select(column => $"{quote(column.Name)} {WriteType(column.Type)}{(column.Nullable ? writesNull ? " NULL" : string.Empty : " NOT NULL")}"));
        if (table.PrimaryKey is { Count: > 0 } key)
        {
            sql.Append(CultureInfo.InvariantCulture, $", PRIMARY KEY ({WriteNames(key)})");
        }

        foreach (DatasetForeignKey link in table.ForeignKeys ?? [])
        {
            sql.Append(CultureInfo.InvariantCulture, $", FOREIGN KEY ({WriteNames(link.Columns)}) REFERENCES {QuoteTable(link.Table)} ({WriteNames(link.References)})");
        }

        return sql.Append(')').ToString();
    }

    private string WriteNames(IEnumerable<string> names) => string.Join(", ", names.Select(quote));

    private string WriteType(string type)
    {
        Match parts = TypeWithSize().Match(type);
        return types.TryGetValue(parts.Groups["name"].Value, out string? name)
            ? name + parts.Groups["size"].Value
            : throw new NestException(NestExitCode.Failed, $"The column type {type} is unknown.", $"Use one of: {string.Join(", ", types.Keys)}.");
    }

    // Our files write a datetime with a T, which Firebird reads as the name of a time zone.
    private string WriteText(DatasetColumn column, string text) =>
        column.Type == "datetime" ? text.Replace("T", momentSeparator, StringComparison.Ordinal) : text;

    private IEnumerable<string> WriteRow(DatasetTable table, IReadOnlyList<JsonElement> row)
    {
        if (row.Count != table.Columns.Count)
        {
            throw new NestException(NestExitCode.Failed, $"A row of {table.Name} does not have {table.Columns.Count} values: {string.Join(", ", row)}", "Correct its line in rows/.");
        }

        return row.Select((value, number) => value.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => "NULL",
            JsonValueKind.True => yes,
            JsonValueKind.False => no,
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.String => $"{textPrefix}'{WriteText(table.Columns[number], value.GetString()!).Replace("'", "''", StringComparison.Ordinal)}'",
            _ => throw new NestException(NestExitCode.Failed, $"A row of {table.Name} holds {value}.", "Use only text, numbers, true, false and null."),
        });
    }

    [GeneratedRegex(@"^(?<name>\w+)(?<size>\(.*\))?$")]
    private static partial Regex TypeWithSize();
}
