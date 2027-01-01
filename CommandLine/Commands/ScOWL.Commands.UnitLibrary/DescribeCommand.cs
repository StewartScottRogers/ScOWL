using ScOWL.Command.Abstractions;
using ScOWL.Databases.Abstractions;
using ScOWL.Foundation;
using ScOWL.Mapping;
using ScOWL.Ontology;
using ScOWL.Rdf;

namespace ScOWL.Commands;

/// <summary><c>scowl describe</c>: says what a class, a table or a property means. It needs no database.</summary>
/// <param name="readers">The formats it can read.</param>
/// <param name="files">Where it reads files from.</param>
public sealed class DescribeCommand(IReadOnlyList<IRdfReader> readers, IFileSource files) : OntologyCommand(readers, files)
{
    /// <inheritdoc/>
    public override string Name => "describe";

    /// <inheritdoc/>
    public override string Summary => "Say what a table, class or property means: describe [name] --ontology <file or folder>...";

    /// <inheritdoc/>
    protected override int RunOnOntology(ScOWLInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        CommandOptions options = CommandOptions.Parse(invocation.Arguments, OntologyOption);
        if (options.Others.Count > 1)
        {
            throw new UsageException($"unexpected argument '{options.Others[1]}'.");
        }

        (OntologyModel ontology, DatabaseMapping mapping) = Load(options.All(OntologyOption), invocation.Error);
        LinkedPlaces places = new(ontology, mapping);
        if (options.Others.Count == 0)
        {
            foreach (OntologyClass item in AllClasses(ontology, mapping, places))
            {
                invocation.Output.WriteLine($"{item.Label}{TablesText(places, item.Iri)}");
            }

            return ScOWLExitCodes.Success;
        }

        string name = options.Others[0];
        OntologyClass[] classes = FindClasses(ontology, mapping, places, name);
        OntologyProperty[] properties = FindProperties(ontology, mapping, name);
        if (classes.Length + properties.Length == 0)
        {
            throw new ScOWLException(ExplainNothingFound(mapping, name));
        }

        foreach (OntologyClass item in classes)
        {
            WriteClass(ontology, places, item, invocation.Output);
        }

        foreach (OntologyProperty property in properties)
        {
            WriteProperty(ontology, places, property, invocation.Output);
        }

        return ScOWLExitCodes.Success;
    }

    private static string ExplainNothingFound(DatabaseMapping mapping, string name)
    {
        string nothing = $"The ontology files say nothing about '{name}'.";
        if (mapping.Tables.Count == 0)
        {
            return $"{nothing} None of them links a table, so ScOWL knows no table names.";
        }

        bool isTableWithoutAClass = mapping.Tables.Any(map => IsNameOfTable(map.Table, name));
        return isTableWithoutAClass
            ? $"The ontology files link the table '{name}', but do not say which class its rows belong to."
            : nothing;
    }

    // A file can link a class to a table when no file declares the class, for example because it was left out. A class
    // can also get a table from rdfs:domain or rdfs:range without anything else naming it.
    private static IEnumerable<OntologyClass> AllClasses(OntologyModel ontology, DatabaseMapping mapping, LinkedPlaces places)
    {
        HashSet<string> declared = ontology.Classes.Select(item => item.Iri).ToHashSet();
        IEnumerable<OntologyClass> onlyLinked = mapping.Tables
            .SelectMany(map => map.Classes)
            .Concat(ontology.DomainsAndRanges().Where(iri => !declared.Contains(iri) && places.OfClass(iri).Length > 0))
            .Distinct()
            .Where(iri => !declared.Contains(iri))
            .Select(iri => new OntologyClass(iri, ontology.NameOf(iri), ontology.CommentOf(iri), []));
        return ontology.Classes
            .Concat(onlyLinked)
            .OrderBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Iri, StringComparer.Ordinal);
    }

    private static OntologyClass[] FindClasses(OntologyModel ontology, DatabaseMapping mapping, LinkedPlaces places, string name)
    {
        OntologyClass[] all = [.. AllClasses(ontology, mapping, places)];
        HashSet<string> classesOfTable = mapping.Tables
            .Where(map => IsNameOfTable(map.Table, name))
            .SelectMany(map => map.Classes)
            .ToHashSet();

        // Without a class of their own, the rows can still get one from rdfs:domain or rdfs:range.
        if (classesOfTable.Count == 0 && mapping.Tables.Any(map => IsNameOfTable(map.Table, name)))
        {
            classesOfTable.UnionWith(all
                .Where(item => places.OfClass(item.Iri).Any(place => place.Value is null && IsNameOfTable(place.Table, name)))
                .Select(item => item.Iri));
        }

        return all
            .Where(item => item.Iri == name || ontology.IsCalled(item.Iri, name) || classesOfTable.Contains(item.Iri))
            .ToArray();
    }

    private static OntologyProperty[] FindProperties(OntologyModel ontology, DatabaseMapping mapping, string name)
    {
        HashSet<string> declared = ontology.Properties.Select(property => property.Iri).ToHashSet();
        IEnumerable<OntologyProperty> onlyLinked = mapping.Tables
            .SelectMany(map => map.Properties)
            .Select(map => map.Property)
            .Distinct()
            .Where(iri => !declared.Contains(iri))
            .Select(iri => new OntologyProperty(iri, ontology.NameOf(iri), ontology.CommentOf(iri), [], [], []));
        return ontology.Properties
            .Concat(onlyLinked)
            .Where(property => property.Iri == name || ontology.IsCalled(property.Iri, name))
            .ToArray();
    }

    private static bool IsNameOfTable(TableName table, string name) => IsSame(table.ToString(), name) || IsSame(table.Name, name);

    private static bool IsSame(string first, string second) => first.Equals(second, StringComparison.OrdinalIgnoreCase);

    private static void WriteHeading(string label, string iri, string? comment, TextWriter output)
    {
        output.WriteLine($"{label}  <{iri}>");
        output.WriteLine($"  {comment ?? "The ontology files give no description of it."}");
    }

    private static void WriteProperty(OntologyModel ontology, LinkedPlaces places, OntologyProperty property, TextWriter output)
    {
        WriteHeading(property.Label, property.Iri, property.Comment, output);
        IReadOnlyList<string> kinds = ontology.PropertyAndKindsOf(property.Iri);
        string[] columns = places.OfProperty(property.Iri)
            .Select(place => $"{place.Table} ({ColumnsText(place.Value)}{(place.IsInverted ? ", read backwards" : string.Empty)})")
            .Distinct()
            .ToArray();
        output.WriteLine($"  In the database: {(columns.Length == 0 ? "not linked to a column" : string.Join(", ", columns))}");
        WriteNames("Property of", property.Domains, ontology, output);
        WriteNames("Its value", property.Ranges, ontology, output);
        WriteNames("Kind of", property.Parents, ontology, output);
        WriteNames("Kinds of it", kinds.Skip(1), ontology, output);
    }

    private static string ColumnsText(ValueMap value)
    {
        IEnumerable<string> columns = value switch
        {
            ColumnValue column => [column.Column],
            ConstantValue constant => [$"always {constant.Term}"],
            TemplateValue template => template.Template.Columns,
            LinkValue { Joins.Count: 0 } => ["the same row"],
            LinkValue link => link.Joins.Select(join => join.Child),
            _ => throw new NotSupportedException($"Unknown value map {value.GetType().Name}."),
        };
        return string.Join(", ", columns);
    }

    private static void WriteClass(OntologyModel ontology, LinkedPlaces places, OntologyClass item, TextWriter output)
    {
        WriteHeading(item.Label, item.Iri, item.Comment, output);
        string[] tables = places.OfClass(item.Iri)
            .Select(place => place.Value is null ? $"{place.Table}" : $"{place.Table} ({ColumnsText(place.Value)})")
            .Distinct()
            .ToArray();
        output.WriteLine($"  In the database: {(tables.Length == 0 ? "not linked to a table" : string.Join(", ", tables))}");
        WriteNames("Kind of", ontology.ClassAndParentsOf(item.Iri).Skip(1), ontology, output);
        WriteNames("Kinds of it", ontology.ClassAndKindsOf(item.Iri).Skip(1), ontology, output);

        IReadOnlyList<string> selfAndParents = ontology.ClassAndParentsOf(item.Iri);
        OntologyProperty[] properties = ontology.Properties
            .Where(property => property.Domains.Any(selfAndParents.Contains))
            .ToArray();
        foreach (OntologyProperty property in properties)
        {
            string range = string.Join(" or ", property.Ranges.Select(ontology.NameOf));
            string comment = property.Comment is null ? string.Empty : $"  {property.Comment}";
            output.WriteLine($"  - {property.Label}  <{property.Iri}>{(range.Length == 0 ? string.Empty : $": {range}")}{comment}");
        }
    }

    private static void WriteNames(string title, IEnumerable<string> iris, OntologyModel ontology, TextWriter output)
    {
        string names = string.Join(", ", iris.Select(ontology.NameOf));
        if (names.Length > 0)
        {
            output.WriteLine($"  {title}: {names}");
        }
    }

    private static string TablesText(LinkedPlaces places, string iri)
    {
        string tables = string.Join(", ", places.OfClass(iri).Select(place => place.Table).Distinct());
        return tables.Length == 0 ? string.Empty : $"  ({tables})";
    }
}
