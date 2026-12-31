using ScOWL.Databases.Abstractions;

namespace ScOWL.Commands;

/// <summary>Compares the names in ontology files with those in a database. Databases differ in how they treat capitals, so these do not count.</summary>
internal static class LinkedNames
{
    private const StringComparison Comparison = StringComparison.OrdinalIgnoreCase;

    internal static bool IsSame(DatabaseColumn existing, (TableName Table, string Column) linked) =>
        IsSame(existing.Table, linked.Table) && linked.Column.Equals(existing.Name, Comparison);

    internal static bool IsSame(TableName existing, TableName linked)
    {
        bool isSameSchema = linked.Schema is null || linked.Schema.Equals(existing.Schema, Comparison);
        return isSameSchema && linked.Name.Equals(existing.Name, Comparison);
    }
}
