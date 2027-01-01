using ScOWL.Rdf;

namespace ScOWL.Ontology;

/// <summary>The classes and properties that the merged files describe. It never changes.</summary>
public sealed class OntologyModel
{
    private static readonly string[] ClassTypes = [Vocabulary.OwlClass, Vocabulary.RdfsClass];
    private static readonly string[] LanguageNamespaces =
    [
        "http://www.w3.org/1999/02/22-rdf-syntax-ns#",
        "http://www.w3.org/2000/01/rdf-schema#",
        "http://www.w3.org/2002/07/owl#",
    ];

    private static readonly string[] PropertyTypes = [Vocabulary.OwlObjectProperty, Vocabulary.OwlDatatypeProperty, Vocabulary.RdfProperty];

    private readonly ILookup<string, string> _narrowerClasses;
    private readonly ILookup<string, string> _narrowerProperties;
    private readonly ILookup<string, string> _inverses;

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
        _inverses = NamedBothWays(graph, Vocabulary.OwlInverseOf);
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

        ILookup<string, string> equalClasses = NamedBothWays(graph, Vocabulary.OwlEquivalentClass);
        ILookup<string, string> equalProperties = NamedBothWays(graph, Vocabulary.OwlEquivalentProperty);
        OntologyClass[] classes = NamesOf(graph, ClassTypes, Vocabulary.RdfsSubClassOf)
            .Union(NamedIn(graph, Vocabulary.OwlEquivalentClass))
            .Select(iri => new OntologyClass(iri.Value, LabelOf(graph, iri), TextOf(graph, iri, Vocabulary.RdfsComment), ParentsOf(graph, iri, Vocabulary.RdfsSubClassOf, equalClasses)))
            .OrderBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Iri, StringComparer.Ordinal)
            .ToArray();
        OntologyProperty[] properties = NamesOf(graph, PropertyTypes, Vocabulary.RdfsSubPropertyOf)
            .Union(NamedIn(graph, Vocabulary.OwlEquivalentProperty))
            .Union(NamedIn(graph, Vocabulary.OwlInverseOf))
            .Select(iri => new OntologyProperty(
                iri.Value,
                LabelOf(graph, iri),
                TextOf(graph, iri, Vocabulary.RdfsComment),
                ParentsOf(graph, iri, Vocabulary.RdfsSubPropertyOf, equalProperties),
                IrisOf(graph, iri, Vocabulary.RdfsDomain),
                IrisOf(graph, iri, Vocabulary.RdfsRange)))
            .OrderBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Iri, StringComparer.Ordinal)
            .ToArray();
        return new OntologyModel(graph, classes, properties);
    }

    /// <summary>
    /// Tells whether the model draws conclusions from a statement with owl:equivalentClass, owl:equivalentProperty or
    /// owl:inverseOf. It does when both sides are named, and neither is a datatype or a term of RDF, RDFS or OWL.
    /// </summary>
    /// <param name="triple">The statement.</param>
    /// <returns>Whether it does.</returns>
    public bool Uses(Triple triple)
    {
        ArgumentNullException.ThrowIfNull(triple);
        return Uses(_graph, triple);
    }

    /// <summary>Finds a class and every kind of it, at any depth. Equivalent classes are kinds of each other.</summary>
    /// <param name="iri">The class.</param>
    /// <returns>The IRIs, starting with the class itself.</returns>
    public IReadOnlyList<string> ClassAndKindsOf(string iri) => Closure(iri, item => _narrowerClasses[item]);

    /// <summary>
    /// Finds every property whose statements are statements of a property too, at any depth: the property itself, more exact
    /// forms and equivalents of it, and the inverses of all of these, whose statements are to be read backwards.
    /// </summary>
    /// <param name="iri">The property.</param>
    /// <returns>The properties and their directions, starting with the property itself.</returns>
    public IReadOnlyList<PropertyDirection> PropertyStatementsOf(string iri) => Closure(
        new PropertyDirection(iri, IsInverted: false),
        item => _narrowerProperties[item.Iri]
            .Select(narrower => item with { Iri = narrower })
            .Concat(_inverses[item.Iri].Select(inverse => new PropertyDirection(inverse, !item.IsInverted))));

    /// <summary>Finds the properties that rdfs:domain gives one of some classes: whatever has one is in that class.</summary>
    /// <param name="classes">The classes.</param>
    /// <returns>The IRIs of the properties.</returns>
    public IReadOnlyList<string> PropertiesWithDomainIn(IEnumerable<string> classes) => SubjectsWithObjectIn(Vocabulary.RdfsDomain, classes);

    /// <summary>Finds the properties that rdfs:range gives one of some classes: every value of one is in that class.</summary>
    /// <param name="classes">The classes.</param>
    /// <returns>The IRIs of the properties.</returns>
    public IReadOnlyList<string> PropertiesWithRangeIn(IEnumerable<string> classes) => SubjectsWithObjectIn(Vocabulary.RdfsRange, classes);

    /// <summary>
    /// Finds everything that rdfs:domain or rdfs:range names. These are classes or datatypes, also when no statement
    /// says which.
    /// </summary>
    /// <returns>The IRIs.</returns>
    public IReadOnlyList<string> DomainsAndRanges() => [.. _graph.With(Vocabulary.RdfsDomain)
        .Concat(_graph.With(Vocabulary.RdfsRange))
        .Select(sourced => sourced.Triple.Object)
        .OfType<Iri>()
        .Select(iri => iri.Value)
        .Distinct()
        .Order(StringComparer.Ordinal)];

    /// <summary>Finds a property and every more exact or equivalent form of it, at any depth. Inverses are not among them.</summary>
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
    private static List<T> Closure<T>(T start, Func<T, IEnumerable<T>> next)
    {
        List<T> found = [start];
        HashSet<T> seen = [start];
        for (int index = 0; index < found.Count; index++)
        {
            found.AddRange(next(found[index]).Where(seen.Add));
        }

        return found;
    }

    private string[] SubjectsWithObjectIn(string predicate, IEnumerable<string> objects)
    {
        HashSet<string> wanted = [.. objects];
        return [.. _graph.With(predicate)
            .Where(sourced => sourced.Triple.Object is Iri iri && wanted.Contains(iri.Value))
            .Select(sourced => sourced.Triple.Subject)
            .OfType<Iri>()
            .Select(iri => iri.Value)
            .Distinct()
            .Order(StringComparer.Ordinal)];
    }

    private static bool Uses(OntologyGraph graph, Triple triple) => IsOfTheOntology(graph, triple.Subject) && IsOfTheOntology(graph, triple.Object);

    // owl:Thing holds everything, which ScOWL cannot say by making it the same as another class.
    private static bool IsOfTheOntology(OntologyGraph graph, RdfTerm term) =>
        term is Iri iri
        && !LanguageNamespaces.Any(start => iri.Value.StartsWith(start, StringComparison.Ordinal))
        && !graph.About(iri, Vocabulary.RdfType).Any(sourced => sourced.Triple.Object is Iri { Value: Vocabulary.RdfsDatatype });

    private static IEnumerable<Iri> NamedIn(OntologyGraph graph, string predicate) =>
        graph.With(predicate)
            .Where(sourced => Uses(graph, sourced.Triple))
            .SelectMany(sourced => new[] { (Iri)sourced.Triple.Subject, (Iri)sourced.Triple.Object });

    // What these predicates say, they say from either side.
    private static ILookup<string, string> NamedBothWays(OntologyGraph graph, string predicate) =>
        graph.With(predicate)
            .Where(sourced => Uses(graph, sourced.Triple))
            .Select(sourced => (First: ((Iri)sourced.Triple.Subject).Value, Second: ((Iri)sourced.Triple.Object).Value))
            .SelectMany(pair => new[] { pair, (First: pair.Second, Second: pair.First) })
            .Distinct()
            .ToLookup(pair => pair.First, pair => pair.Second);

    // Two that are equivalent are each a kind of the other.
    private static string[] ParentsOf(OntologyGraph graph, Iri iri, string predicate, ILookup<string, string> equals) =>
        [.. IrisOf(graph, iri, predicate)
            .Union(equals[iri.Value].Where(other => other != iri.Value))
            .Order(StringComparer.Ordinal)];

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
