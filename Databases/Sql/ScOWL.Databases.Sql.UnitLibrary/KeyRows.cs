using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sql;

/// <summary>Puts keys together from rows that each name one column of a key.</summary>
public static class KeyRows
{
    /// <summary>Puts them together.</summary>
    /// <param name="primary">For each column of a primary key: schema, table and column. The columns of a key are in its order.</param>
    /// <param name="foreign">
    /// For each column of a foreign key: schema, table, a text that names the key within its table, column, and the schema,
    /// table and column that it points to. The columns of a key are in its order.
    /// </param>
    /// <returns>The keys.</returns>
    public static DatabaseKeys Read(IEnumerable<IReadOnlyList<object?>> primary, IEnumerable<IReadOnlyList<object?>> foreign) => new(
        [.. primary
            .GroupBy(row => ReadTable(row, 0), row => (string)row[2]!)
            .Select(key => new PrimaryKey(key.Key, [.. key]))],
        [.. foreign
            .GroupBy(row => (Table: ReadTable(row, 0), Name: (string)row[2]!, Parent: ReadTable(row, 4)), row => (Column: (string)row[3]!, Parent: (string)row[6]!))
            .Select(key => new ForeignKey(key.Key.Table, [.. key.Select(pair => pair.Column)], key.Key.Parent, [.. key.Select(pair => pair.Parent)]))]);

    private static TableName ReadTable(IReadOnlyList<object?> row, int first) => new((string?)row[first], (string)row[first + 1]!);
}
