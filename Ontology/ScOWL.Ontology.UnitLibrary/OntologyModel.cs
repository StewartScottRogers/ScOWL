using ScOWL.Rdf;

namespace ScOWL.Ontology;

/// <summary>The classes and properties that the merged files describe. It never changes.</summary>
public sealed class OntologyModel
{
    private static readonly string[] ClassTypes = [Vocabulary.OwlClass, Vocabulary.RdfsClass];
    private static readonly string[] PropertyTypes = [Vocabulary.OwlObjectProperty, Vocabulary.OwlDatatypeProperty, Vocabulary.RdfProperty];

    private readonly ILookup<string, string> _narrowerClasses;
    private readonly ILookup<string, string> _narrowerProperties;

    private readonly OntologyGraph _graph;

    private OntologyModel(OntologyGraph graph, IReadOnlyList<OntologyClass> classes, IReadOnlyList<OntologyProperty> properties)
    {
        _graph = graph;
        Classes = classes;
        Properties = properties;
        _narrowerClasses = classes
            .SelectMany(item => item.Parents.Select(parent => (parent, item.Iri)))
            .ToLookup(pair => pair.parent, pair => pair.Iri);
        _narrowerProperties = properties
            .SelectMany(item => item.Parents.Select(parent => (parent, item.Iri)))
            .ToLookup(pair => pair.parent, pair => pair.Iri);
    }

    /// <summary>Gets every class, in the order of their labels.</summary>
    public IReadOnlyList<OntologyClass> Classes { get; }

    /// <summary>Gets every property, in the order of their labels.</summary>
    public IReadOnlyList<OntologyProperty> Properties { get; }

    /// <summary>Finds the classes and properties in merged statements.</summary>
    /// <param name="graph">The statements.</param>
    /// <returns>The model.</returns>
    /// <exception cref="OntologyConflictException">The statements contradict each other.</exception>
    public static OntologyModel Build(OntologyGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ThrowIfAPropertyIsBothKinds(graph);

        OntologyClass[] classes = NamesOf(graph, ClassTypes, Vocabulary.RdfsSubClassOf)
            .Select(iri => new OntologyClass(iri.Value, LabelOf(graph, iri), TextOf(graph, iri, Vocabulary.RdfsComment), IrisOf(graph, iri, Vocabulary.RdfsSubClassOf)))
            .OrderBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Iri, StringComparer.Ordinal)
            .ToArray();
        OntologyProperty[] properties = NamesOf(graph, PropertyTypes, Vocabulary.RdfsSubPropertyOf)
            .Select(iri => new OntologyProperty(
                iri.Value,
                LabelOf(graph, iri),
                TextOf(graph, iri, Vocabulary.RdfsComment),
                IrisOf(graph, iri, Vocabulary.RdfsSubPropertyOf),
                IrisOf(graph, iri, Vocabulary.RdfsDomain),
                IrisOf(graph, iri, Vocabulary.RdfsRange)))
            .OrderBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Iri, StringComparer.Ordinal)
            .ToArray();
        return new OntologyModel(graph, classes, properties);
    }

    /// <summary>Finds a class and every kind of it, at any depth.</summary>
    /// <param name="iri">The class.</param>
    /// <returns>The IRIs, starting with the class itself.</returns>
    public IReadOnlyList<string> ClassAndKindsOf(string iri) => Closure(iri, item => _narrowerClasses[item]);

    /// <summary>Finds a property and every more exact form of it, at any depth.</summary>
    /// <param name="iri">The property.</param>
    /// <returns>The IRIs, starting with the property itself.</returns>
    public IReadOnlyList<string> PropertyAndKindsOf(string iri) => Closure(iri, item => _narrowerProperties[item]);

    /// <summary>Finds a class and everything that it is a kind of, at any depth.</summary>
    /// <param name="iri">The class.</param>
    /// <returns>The IRIs, starting with the class itself.</returns>
    public IReadOnlyList<string> ClassAndParentsOf(string iri) =>
        Closure(iri, item => Classes.FirstOrDefault(candidate => candidate.Iri == item)?.Parents ?? []);

    /// <summary>Finds a property and everything that it is a more exact form of, at any depth.</summary>
    /// <param name="iri">The property.</param>
    /// <returns>The IRIs, starting with the property itself.</returns>
    public IReadOnlyList<string> PropertyAndParentsOf(string iri) =>
        Closure(iri, item => Properties.FirstOrDefault(candidate => candidate.Iri == item)?.Parents ?? []);

    /// <summary>Gets the name for people of any IRI: its label, or else the last part of the IRI.</summary>
    /// <param name="iri">The IRI.</param>
    /// <returns>The name.</returns>
    public string NameOf(string iri) => LabelOf(_graph, new Iri(iri));

    /// <summary>Gets what the files say that an IRI means, also when none of them says that it is a class or a property.</summary>
    /// <param name="iri">The IRI.</param>
    /// <returns>The comment, or null when there is none.</returns>
    public string? CommentOf(string iri) => TextOf(_graph, new Iri(iri), Vocabulary.RdfsComment);

    /// <summary>Tells whether a text is one of the names of an IRI: any of its labels, in any language, or its last part.</summary>
    /// <param name="iri">The IRI.</param>
    /// <param name="name">The text. Capitals do not matter.</param>
    /// <returns>Whether it is.</returns>
    public bool IsCalled(string iri, string name) =>
        _graph.About(new Iri(iri), Vocabulary.RdfsLabel)
            .Select(sourced => sourced.Triple.Object)
            .OfType<Literal>()
            .Select(label => label.Text)
            .Append(LastPartOf(iri))
            .Contains(name, StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets the last part of an IRI, after its last <c>#</c> or <c>/</c>.</summary>
    /// <param name="iri">The IRI.</param>
    /// <returns>The last part.</returns>
    public static string LastPartOf(string iri)
    {
        ArgumentNullException.ThrowIfNull(iri);
        return iri[(iri.LastIndexOfAny(['#', '/']) + 1)..];
    }

    // Remembers what it has seen, so that files whose classes are kinds of each other do no harm.
    private static List<string> Closure(string start, Func<string, IEnumerable<string>> next)
    {
        List<string> found = [start];
        HashSet<string> seen = [start];
        for (int index = 0; index < found.Count; index++)
        {
            found.AddRange(next(found[index]).Where(seen.Add));
        }

        return found;
    }

    private static void ThrowIfAPropertyIsBothKinds(OntologyGraph graph)
    {
        IEnumerable<SourcedTriple[]> kindsByProperty = graph.With(Vocabulary.RdfType)
            .Where(sourced => sourced.Triple.Object is Iri { Value: Vocabulary.OwlObjectProperty or Vocabulary.OwlDatatypeProperty })
            .GroupBy(sourced => sourced.Triple.Subject)
            .Select(group => group.ToArray());
        SourcedTriple[]? conflict = kindsByProperty.FirstOrDefault(kinds => kinds.Length > 1);
        if (conflict is not null)
        {
            throw new OntologyConflictException($"{conflict[0].Triple.Subject} is both an object property and a datatype property", conflict[0], conflict[1]);
        }
    }

    private static IEnumerable<Iri> NamesOf(OntologyGraph graph, string[] types, string parentPredicate)
    {
        IEnumerable<RdfTerm> declared = graph.With(Vocabulary.RdfType)
            .Where(sourced => sourced.Triple.Object is Iri type && types.Contains(type.Value))
            .Select(sourced => sourced.Triple.Subject);
        IEnumerable<RdfTerm> implied = graph.With(parentPredicate)
            .SelectMany(sourced => new[] { sourced.Triple.Subject, sourced.Triple.Object });
        return declared.Concat(implied).OfType<Iri>().Distinct();
    }

    private static string LabelOf(OntologyGraph graph, Iri iri) =>
        TextOf(graph, iri, Vocabulary.RdfsLabel) ?? LastPartOf(iri.Value);

    // English or no language first; otherwise the first by language tag, so that the order of the files does not matter.
    private static string? TextOf(OntologyGraph graph, Iri iri, string predicate) =>
        graph.About(iri, predicate)
            .Select(sourced => sourced.Triple.Object)
            .OfType<Literal>()
            .OrderBy(literal => literal.Language is null or "en" ? 0 : 1)
            .ThenBy(literal => literal.Language, StringComparer.Ordinal)
            .ThenBy(literal => literal.Text, StringComparer.Ordinal)
            .FirstOrDefault()?.Text;

    private static string[] IrisOf(OntologyGraph graph, Iri iri, string predicate) =>
        graph.About(iri, predicate)
            .Select(sourced => sourced.Triple.Object)
            .OfType<Iri>()
            .Select(value => value.Value)
            .Order(StringComparer.Ordinal)
            .ToArray();
}
