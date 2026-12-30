using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Oracle;

/// <summary>What sorts of value the columns hold.</summary>
internal sealed class ColumnTypes
{
    private readonly Dictionary<(TableName Table, string Column), ColumnType> _types = [];

    internal ColumnTypes(IReadOnlyList<TableColumn> columns)
    {
        foreach (TableColumn column in columns)
        {
            _types[(column.Column.Table, column.Column.Name)] = column.Type;
            if (column.NeedsNoSchema)
            {
                _types[(new TableName(null, column.Column.Table.Name), column.Column.Name)] = column.Type;
            }
        }
    }

    internal ColumnType Find(TableName table, string column) => _types.GetValueOrDefault((table, column), ColumnType.Other);
}
