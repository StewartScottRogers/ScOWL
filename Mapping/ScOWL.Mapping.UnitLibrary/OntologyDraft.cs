using ScOWL.Databases.Abstractions;

namespace ScOWL.Mapping;

/// <summary>
/// A first ontology for a database, with its links to the tables. As in the W3C's Direct Mapping, a table becomes a class, and
/// a column and a foreign key become properties. A database does not say what they mean, so a person has to correct it.
/// </summary>
public sealed class OntologyDraft
{
    private readonly string _start;
    private readonly DraftTable[] _tables;

    private OntologyDraft(string start, DraftTable[] tables, IReadOnlyList<string> omissions)
    {
        _start = start;
        _tables = tables;
        Omissions = omissions;
    }

    /// <summary>Gets a sentence for everything that could not be described.</summary>
    public IReadOnlyList<string> Omissions { get; }

    /// <summary>Gets a value indicating whether there is nothing to write.</summary>
    public bool IsEmpty => _tables.Length == 0;

    /// <summary>Tells whether names can be made by writing them after a text.</summary>
    /// <param name="start">The text.</param>
    /// <returns>Whether it is an absolute IRI that ends in a slash or a hash.</returns>
    public static bool CanStartWith(string start)
    {
        ArgumentNullException.ThrowIfNull(start);
        return start[^Math.Min(1, start.Length)..] is "/" or "#"
            && !start.Any(character => character <= ' ' || "<>\"{}|^`\\".Contains(character, StringComparison.Ordinal))
            && Uri.TryCreate(start, UriKind.Absolute, out Uri? iri)
            && start.StartsWith(iri.Scheme + ":", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Makes a draft.</summary>
    /// <param name="columns">The columns of the database.</param>
    /// <param name="keys">Its keys.</param>
    /// <param name="start">What every new IRI begins with.</param>
    /// <returns>The draft.</returns>
    public static OntologyDraft Create(IReadOnlyList<DatabaseColumn> columns, DatabaseKeys keys, string start)
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(keys);
        Dictionary<TableName, PrimaryKey> primaryKeys = keys.PrimaryKeys.ToDictionary(key => key.Table);
        ILookup<bool, IGrouping<TableName, DatabaseColumn>> byKey = columns
            .GroupBy(column => column.Table)
            .ToLookup(table => primaryKeys.ContainsKey(table.Key));
        TableName[] named = [.. byKey[true].Select(table => table.Key)];
        HashSet<string> shared = [.. named.GroupBy(table => table.Name, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key)];
        DraftNames classNames = new();
        Dictionary<TableName, string> names = named.ToDictionary(
            table => table,
            table => classNames.Add(shared.Contains(table.Name) ? $"{table.Schema}_{table.Name}" : table.Name));

        ILookup<bool, ForeignKey> links = keys.ForeignKeys.Where(key => names.ContainsKey(key.Table)).ToLookup(key => names.ContainsKey(key.Parent));
        ILookup<TableName, ForeignKey> linksByTable = links[true].ToLookup(key => key.Table);
        DraftTable[] tables = [.. byKey[true].Select(table => new DraftTable(table.Key, names[table.Key], primaryKeys[table.Key], [.. table], [.. linksByTable[table.Key]], names))];
        string[] omissions =
        [
            .. byKey[false].Select(table => $"{table.Key} has no primary key, so nothing says which row is which. It is left out."),
            .. links[false].Select(key => $"the link from {key.Table} ({string.Join(", ", key.Columns)}) to {key.Parent} is left out, because {key.Parent} is."),
        ];
        return new OntologyDraft(start, tables, omissions);
    }

    /// <summary>Writes the draft as Turtle.</summary>
    /// <param name="output">Where it goes.</param>
    public void Write(TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);
        output.WriteLine($$"""
            # A first draft, which 'scowl draft' made from the tables of a database.
            # A person has to check it. A database knows the names of its columns, but not what they mean:
            #   1. Give classes and properties the names that people use, and say in rdfs:comment what they mean.
            #   2. Take out what nobody will ask about.
            #   3. Add what the database does not say, such as rdfs:subClassOf.
            @prefix db:   <{{_start}}> .
            @prefix map:  <{{_start}}map/> .
            @prefix owl:  <http://www.w3.org/2002/07/owl#> .
            @prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .
            @prefix rr:   <http://www.w3.org/ns/r2rml#> .
            @prefix xsd:  <http://www.w3.org/2001/XMLSchema#> .
            """);
        foreach (DraftTable table in _tables)
        {
            table.Write(_start, output);
        }
    }
}
