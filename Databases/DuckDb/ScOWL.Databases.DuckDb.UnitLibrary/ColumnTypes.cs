using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.DuckDb;

/// <summary>What sorts of value the columns hold. To DuckDB, capitals in a name make no difference.</summary>
internal sealed class ColumnTypes
{
    // The schema of a table that is named without one.
    private const string UsualSchema = "MAIN";

    private readonly Dictionary<(string Schema, string Table, string Column), ColumnType> _types = [];

    internal ColumnTypes(IReadOnlyList<DatabaseColumn> columns)
    {
        foreach (DatabaseColumn column in columns)
        {
            _types[KeyOf(column.Table, column.Name)] = ReadType(column.DataType);
        }
    }

    internal ColumnType Find(TableName table, string column) => _types.GetValueOrDefault(KeyOf(table, column), ColumnType.Other);

    private static ColumnType ReadType(string dataType) => dataType.Split('(')[0] switch
    {
        "TINYINT" or "SMALLINT" or "INTEGER" or "BIGINT" or "HUGEINT" or "UTINYINT" or "USMALLINT" or "UINTEGER" or "UBIGINT" => ColumnType.WholeNumber,
        "DECIMAL" when !dataType.EndsWith(']') => ColumnType.ExactNumber,
        "FLOAT" or "DOUBLE" => ColumnType.RealNumber,
        "VARCHAR" => ColumnType.Text,
        "DATE" or "TIMESTAMP" or "TIMESTAMP_S" or "TIMESTAMP_MS" or "TIMESTAMP_NS" => ColumnType.Moment,
        "TIMESTAMP WITH TIME ZONE" => ColumnType.MomentInUtc,
        _ => ColumnType.Other,
    };

    private static (string, string, string) KeyOf(TableName table, string column) =>
        (table.Schema?.ToUpperInvariant() ?? UsualSchema, table.Name.ToUpperInvariant(), column.ToUpperInvariant());
}
