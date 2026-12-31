using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.PostgreSql;

/// <summary>What sorts of value the columns hold.</summary>
internal sealed class ColumnTypes
{
    private readonly Dictionary<(TableName Table, string Column), ColumnType> _types = [];

    internal ColumnTypes(IReadOnlyList<VisibleColumn> columns)
    {
        foreach (VisibleColumn visible in columns)
        {
            DatabaseColumn column = visible.Column;
            ColumnType type = ReadType(column.DataType);
            _types[(column.Table, column.Name)] = type;
            if (visible.NeedsNoSchema)
            {
                _types[(new TableName(null, column.Table.Name), column.Name)] = type;
            }
        }
    }

    internal ColumnType Find((TableName Table, string Column) column) => _types.GetValueOrDefault(column, ColumnType.Other);

    private static ColumnType ReadType(string dataType) => dataType.Split('(')[0] switch
    {
        "smallint" or "integer" or "bigint" => ColumnType.WholeNumber,
        "numeric" or "real" or "double precision" => ColumnType.Number,
        "text" or "character varying" or "character" => ColumnType.Text,
        "uuid" => ColumnType.Uuid,
        _ => ColumnType.Other,
    };
}
