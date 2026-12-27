using ScOWL.Command.Abstractions;
using ScOWL.Databases.Abstractions;
using ScOWL.Foundation;
using ScOWL.Mapping;
using ScOWL.Ontology;
using ScOWL.Rdf;

namespace ScOWL.Commands;

/// <summary><c>scowl describe</c>: says what a class or a table means. It needs no database.</summary>
/// <param name="readers">The formats it can read.</param>
/// <param name="files">Where it reads files from.</param>
public sealed class DescribeCommand(IReadOnlyList<IRdfReader> readers, IFileSource files) : OntologyCommand(readers, files)
{
    /// <inheritdoc/>
    public override string Name => "describe";

    /// <inheritdoc/>
    public override string Summary => "Say what a table or class means: describe [name] --ontology <file or folder>...";

    /// <inheritdoc/>
    protected override int RunOnOntology(ScOWLInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        CommandOptions options = CommandOptions.Parse(invocation.Arguments, OntologyOption);
        if (options.Others.Count > 1)
        {
            throw new UsageException($"unexpected argument '{options.Others[1]}'.");
        }

        (OntologyModel ontology, DatabaseMapping mapping) = Load(options.All(OntologyOption));
        if (options.Others.Count == 0)
        {
            foreach (OntologyClass item in ontology.Classes)
            {
                invocation.Output.WriteLine($"{item.Label}{TablesText(ontology, mapping, item.Iri)}");
            }

            return ScOWLExitCodes.Success;
        }

        string name = options.Others[0];
        OntologyClass[] found = Find(ontology, mapping, name);
        if (found.Length == 0)
        {
            throw new ScOWLException($"The ontology files say nothing about '{name}'.");
        }

        foreach (OntologyClass item in found)
        {
            Write(ontology, mapping, item, invocation.Output);
        }

        return ScOWLExitCodes.Success;
    }

    private static OntologyClass[] Find(OntologyModel ontology, DatabaseMapping mapping, string name)
    {
        HashSet<string> classesOfTable = mapping.Tables
            .Where(map => IsSame(map.Table.ToString(), name) || IsSame(map.Table.Name, name))
            .SelectMany(map => map.Classes)
            .ToHashSet();
        return ontology.Classes
            .Where(item => item.Iri == name || IsSame(item.Label, name) || IsSame(OntologyModel.LastPartOf(item.Iri), name) || classesOfTable.Contains(item.Iri))
            .ToArray();
    }

    private static bool IsSame(string first, string second) => first.Equals(second, StringComparison.OrdinalIgnoreCase);

    private static void Write(OntologyModel ontology, DatabaseMapping mapping, OntologyClass item, TextWriter output)
    {
        output.WriteLine($"{item.Label}  <{item.Iri}>");
        if (item.Comment is not null)
        {
            output.WriteLine($"  {item.Comment}");
        }

        TableName[] tables = TablesOf(ontology, mapping, item.Iri);
        output.WriteLine(tables.Length == 0 ? "  In the database: not linked to a table" : $"  In the database: {string.Join(", ", tables.AsEnumerable())}");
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

    private static string TablesText(OntologyModel ontology, DatabaseMapping mapping, string iri)
    {
        string tables = string.Join(", ", TablesOf(ontology, mapping, iri).AsEnumerable());
        return tables.Length == 0 ? string.Empty : $"  ({tables})";
    }

    private static TableName[] TablesOf(OntologyModel ontology, DatabaseMapping mapping, string iri)
    {
        IReadOnlyList<string> kinds = ontology.ClassAndKindsOf(iri);
        return mapping.Tables
            .Where(map => map.Classes.Any(kinds.Contains))
            .Select(map => map.Table)
            .Distinct()
            .ToArray();
    }
}
