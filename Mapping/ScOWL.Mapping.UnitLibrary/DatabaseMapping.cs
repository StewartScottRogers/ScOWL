using ScOWL.Databases.Abstractions;

namespace ScOWL.Mapping;

/// <summary>Every link between the ontology and the tables. It never changes.</summary>
/// <param name="tables">The maps.</param>
public sealed class DatabaseMapping(IReadOnlyList<TableMap> tables)
{
    private readonly Dictionary<string, TableMap> _byId = tables.ToDictionary(table => table.Id, StringComparer.Ordinal);

    /// <summary>Gets the maps.</summary>
    public IReadOnlyList<TableMap> Tables { get; } = tables;

    /// <summary>Finds a map by its name.</summary>
    /// <param name="id">The name.</param>
    /// <returns>The map.</returns>
    public TableMap Find(string id) => _byId[id];

    /// <summary>Lists every column that the maps use, once each.</summary>
    /// <returns>The tables and columns.</returns>
    public IEnumerable<(TableName Table, string Column)> UsedColumns() =>
        Tables.SelectMany(UsedColumnsOf).Distinct();

    /// <summary>Lists every table that the maps use without any of its columns, because all they say of its rows is fixed.</summary>
    /// <returns>The tables.</returns>
    public IEnumerable<TableName> TablesWithoutUsedColumns() =>
        Tables.Select(map => map.Table).Except(UsedColumns().Select(used => used.Table));

    private IEnumerable<(TableName Table, string Column)> UsedColumnsOf(TableMap map)
    {
        IEnumerable<(TableName, string)> ofValues = map.Properties.SelectMany(property => property.Value switch
        {
            ColumnValue column => [(map.Table, column.Column)],
            ConstantValue => [],
            TemplateValue template => template.Template.Columns.Select(column => (map.Table, column)),
            LinkValue link => link.Joins.SelectMany(join => new[] { (map.Table, join.Child), (Find(link.ParentId).Table, join.Parent) }),
            _ => throw new NotSupportedException($"Unknown value map {property.Value.GetType().Name}."),
        });
        return map.Subject.Columns.Select(column => (map.Table, column)).Concat(ofValues);
    }
}
