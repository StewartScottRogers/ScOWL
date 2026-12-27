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
public sealed partial class SqlDialect(IReadOnlyDictionary<string, string> types, string textPrefix, Func<string, string> quote, string yes = "1", string no = "0")
{
    // SQL Server takes at most 1000 rows in one INSERT.
    private const int RowsInOneInsert = 500;

    /// <summary>Gets the SQL of SQL Server.</summary>
    public static SqlDialect SqlServer { get; } = new(
        new Dictionary<string, string> { ["int"] = "int", ["bool"] = "bit", ["date"] = "date", ["datetime"] = "datetime2(0)", ["text"] = "nvarchar", ["decimal"] = "decimal" },
        "N",
        name => $"[{name.Replace("]", "]]", StringComparison.Ordinal)}]");

    /// <summary>Gets the SQL of SQLite, which has no types for dates and truth: they are text, and 0 or 1.</summary>
    public static SqlDialect Sqlite { get; } = new(
        new Dictionary<string, string> { ["int"] = "INTEGER", ["bool"] = "BOOLEAN", ["date"] = "DATE", ["datetime"] = "DATETIME", ["text"] = "VARCHAR", ["decimal"] = "DECIMAL" },
        string.Empty,
        QuoteWithQuotes);

    /// <summary>Gets the SQL of PostgreSQL.</summary>
    public static SqlDialect Postgres { get; } = new(
        new Dictionary<string, string> { ["int"] = "integer", ["bool"] = "boolean", ["date"] = "date", ["datetime"] = "timestamp(0)", ["text"] = "varchar", ["decimal"] = "numeric" },
        string.Empty,
        QuoteWithQuotes,
        "TRUE",
        "FALSE");

    /// <summary>Puts a name in quotes. A schema in front, as in Sales.Customer, is quoted by itself.</summary>
    /// <param name="table">A table of a dataset.</param>
    /// <returns>The quoted name.</returns>
    public string QuoteTable(string table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return string.Join('.', table.Split('.').Select(quote));
    }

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
            foreach (IReadOnlyList<JsonElement>[] some in rows?[table.Name].Chunk(RowsInOneInsert) ?? [])
            {
                yield return $"INSERT INTO {QuoteTable(table.Name)} VALUES\n{string.Join(",\n", some.Select(row => $"({string.Join(", ", WriteRow(table, row))})"))}";
            }
        }
    }

    private static string QuoteWithQuotes(string name) => $"\"{name.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    private string WriteCreate(DatasetTable table)
    {
        StringBuilder sql = new($"CREATE TABLE {QuoteTable(table.Name)} (");
        sql.AppendJoin(", ", table.Columns.Select(column => $"{quote(column.Name)} {WriteType(column.Type)}{(column.Nullable ? " NULL" : " NOT NULL")}"));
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

    private IEnumerable<string> WriteRow(DatasetTable table, IReadOnlyList<JsonElement> row)
    {
        if (row.Count != table.Columns.Count)
        {
            throw new NestException(NestExitCode.Failed, $"A row of {table.Name} does not have {table.Columns.Count} values: {string.Join(", ", row)}", "Correct its line in rows/.");
        }

        return row.Select(value => value.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => "NULL",
            JsonValueKind.True => yes,
            JsonValueKind.False => no,
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.String => $"{textPrefix}'{value.GetString()!.Replace("'", "''", StringComparison.Ordinal)}'",
            _ => throw new NestException(NestExitCode.Failed, $"A row of {table.Name} holds {value}.", "Use only text, numbers, true, false and null."),
        });
    }

    [GeneratedRegex(@"^(?<name>\w+)(?<size>\(.*\))?$")]
    private static partial Regex TypeWithSize();
}
