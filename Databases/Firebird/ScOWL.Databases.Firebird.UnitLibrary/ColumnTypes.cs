using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Firebird;

/// <summary>What sorts of value the columns hold.</summary>
internal sealed class ColumnTypes(IReadOnlyList<TableColumn> columns)
{
    private readonly Dictionary<(string Table, string Column), TableColumn> _columns = columns.ToDictionary(column => (column.Column.Table.Name, column.Column.Name));

    internal ColumnType Find(TableName table, string column) => FindColumn(table, column)?.Type ?? ColumnType.Other;

    internal int FindLength(TableName table, string column) => FindColumn(table, column)?.Length ?? 0;

    private TableColumn? FindColumn(TableName table, string column) => _columns.GetValueOrDefault((table.Name, column));
}
