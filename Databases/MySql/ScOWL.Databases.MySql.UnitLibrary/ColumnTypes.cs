using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.MySql;

/// <summary>What sorts of value the columns hold.</summary>
internal sealed class ColumnTypes
{
    private readonly Dictionary<(string? Schema, string Table, string Column), ColumnType> _types = [];

    /// <param name="columns">The columns.</param>
    /// <param name="database">The database of tables whose schema is not named.</param>
    internal ColumnTypes(IReadOnlyList<DatabaseColumn> columns, string database)
    {
        foreach (DatabaseColumn column in columns)
        {
            ColumnType type = ReadType(column.DataType);
            _types[KeyOf(column.Table, column.Name)] = type;
            if (string.Equals(column.Table.Schema, database, StringComparison.OrdinalIgnoreCase))
            {
                _types[KeyOf(column.Table with { Schema = null }, column.Name)] = type;
            }
        }
    }

    internal ColumnType Find(TableName table, string column) => _types.GetValueOrDefault(KeyOf(table, column), ColumnType.Other);

    private static ColumnType ReadType(string dataType) => dataType is "tinyint(1)" or "bit(1)"
        ? ColumnType.Truth
        : dataType.Split('(', ' ')[0] switch
        {
            "tinyint" or "smallint" or "mediumint" or "int" or "bigint" or "year" => ColumnType.WholeNumber,
            "decimal" or "float" or "double" => ColumnType.Number,
            "char" or "varchar" or "tinytext" or "text" or "mediumtext" or "longtext" or "enum" or "set" => ColumnType.Text,
            "date" or "datetime" or "timestamp" => ColumnType.Moment,
            _ => ColumnType.Other,
        };

    private static (string?, string, string) KeyOf(TableName table, string column) =>
        (table.Schema?.ToUpperInvariant(), table.Name.ToUpperInvariant(), column.ToUpperInvariant());
}
