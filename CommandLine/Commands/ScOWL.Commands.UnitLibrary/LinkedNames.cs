using ScOWL.Databases.Abstractions;

namespace ScOWL.Commands;

/// <summary>Compares the names in ontology files with those in a database. Databases differ in how they treat capitals, so these do not count.</summary>
internal static class LinkedNames
{
    private const StringComparison Comparison = StringComparison.OrdinalIgnoreCase;

    /// <summary>
    /// Says which table a name in the ontology files means. A name such as <c>Person.Address</c> reads as a table in a schema.
    /// Where there is no such table, but one whose whole name is that, it means that one, as it does in a question.
    /// </summary>
    internal static TableName Find(IReadOnlyList<DatabaseColumn> existing, TableName linked, IReadOnlySet<TableName> own)
    {
        if (linked.Schema is null || existing.Any(column => IsSame(column.Table, linked, own)))
        {
            return linked;
        }

        TableName whole = new(null, linked.ToString());
        return existing.Any(column => IsSame(column.Table, whole, own)) ? whole : linked;
    }

    // A name without a schema means one of the connection's own tables, which ReadColumns() lists. It does not mean a table
    // of the same name that was read only because another link names its schema.
    internal static bool IsSame(DatabaseColumn existing, (TableName Table, string Column) linked, IReadOnlySet<TableName> own) =>
        IsSame(existing.Table, linked.Table, own) && linked.Column.Equals(existing.Name, Comparison);

    internal static bool IsSame(TableName existing, TableName linked, IReadOnlySet<TableName> own)
    {
        if (linked.Schema is null && !own.Contains(existing))
        {
            return false;
        }

        bool isSameSchema = linked.Schema is null || linked.Schema.Equals(existing.Schema, Comparison);
        return isSameSchema && linked.Name.Equals(existing.Name, Comparison);
    }
}
