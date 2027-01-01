using ScOWL.Databases.Abstractions;
using ScOWL.Mapping;
using ScOWL.Ontology;
using ScOWL.Rdf;

namespace ScOWL.Commands;

/// <summary>Finds where in the tables a question finds the things of a class, or the values of a property. It follows the rules of <c>ask</c>.</summary>
internal sealed class LinkedPlaces(OntologyModel ontology, DatabaseMapping mapping)
{
    private readonly ILookup<string, (TableMap Map, ValueMap Value)> _links = mapping.Tables
        .SelectMany(map => map.Properties.Select(link => (link.Property, Place: (map, link.Value))))
        .ToLookup(link => link.Property, link => link.Place);

    private readonly Dictionary<string, IReadOnlyList<PropertyDirection>> _statements = [];

    /// <summary>
    /// Finds the tables that hold things of a class. Without a value, the thing is the one that a row describes;
    /// with one, it is the value.
    /// </summary>
    internal (TableName Table, ValueMap? Value)[] OfClass(string iri)
    {
        IReadOnlyList<string> wanted = ontology.ClassAndKindsOf(iri);
        IEnumerable<(TableName Table, ValueMap? Value)> ofTables = mapping.Tables
            .Where(map => IsIn(map, wanted))
            .Select(map => (map.Table, (ValueMap?)null));

        // rdfs:domain is about what has the property, and rdfs:range about its value. Read backwards, these change places.
        IEnumerable<(TableName Table, ValueMap? Value)> ofProperties = Links(ontology.PropertiesWithDomainIn(wanted))
            .Select(found => (found.Map, found.Value, IsValue: found.IsInverted))
            .Concat(Links(ontology.PropertiesWithRangeIn(wanted)).Select(found => (found.Map, found.Value, IsValue: !found.IsInverted)))
            .Where(found => found.IsValue
                ? IsThing(found.Value) && !LeadsToARowIn(found.Map, found.Value, wanted)
                : !IsIn(found.Map, wanted))
            .Select(found => (found.Map.Table, found.IsValue ? found.Value : null));
        return [.. ofTables.Concat(ofProperties).Distinct()];
    }

    /// <summary>Finds the tables that hold statements of a property. Read backwards, the row's thing is the value.</summary>
    internal (TableName Table, ValueMap Value, bool IsInverted)[] OfProperty(string iri)
    {
        HashSet<PropertyDirection> wanted = [.. StatementsOf(iri)];
        return [.. mapping.Tables.SelectMany(map => map.Properties.SelectMany(link => new[] { false, true }
            .Where(isInverted => wanted.Contains(new PropertyDirection(link.Property, isInverted)) && (!isInverted || IsThing(link.Value)))
            .Select(isInverted => (map.Table, link.Value, isInverted))))];
    }

    // Read backwards, only a value that is a thing says something: a text can have no property.
    private static bool IsThing(ValueMap value) => value is TemplateValue or LinkValue or ConstantValue { Term: Iri };

    private static bool IsIn(TableMap map, IReadOnlyList<string> classes) => map.Classes.Any(classes.Contains);

    // A join finds a row of the other table, and that table's class answers for it already.
    private bool LeadsToARowIn(TableMap map, ValueMap value, IReadOnlyList<string> classes) =>
        value is LinkValue link
        && mapping.Find(link.ParentId) is TableMap parent
        && (link.Joins.Count > 0 || parent.Table == map.Table)
        && IsIn(parent, classes);

    private IEnumerable<(TableMap Map, ValueMap Value, bool IsInverted)> Links(IEnumerable<string> properties) => properties
        .SelectMany(StatementsOf)
        .Distinct()
        .SelectMany(wanted => _links[wanted.Iri]
            .Where(link => !wanted.IsInverted || IsThing(link.Value))
            .Select(link => (link.Map, link.Value, wanted.IsInverted)));

    private IReadOnlyList<PropertyDirection> StatementsOf(string iri)
    {
        if (!_statements.TryGetValue(iri, out IReadOnlyList<PropertyDirection>? found))
        {
            found = ontology.PropertyStatementsOf(iri);
            _statements.Add(iri, found);
        }

        return found;
    }
}
