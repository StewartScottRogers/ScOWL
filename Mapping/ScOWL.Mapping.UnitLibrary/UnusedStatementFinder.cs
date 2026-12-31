using ScOWL.Ontology;
using ScOWL.Rdf;

namespace ScOWL.Mapping;

/// <summary>
/// Finds the statements that OWL draws conclusions from and ScOWL does not. Statements that only forbid something, such as
/// owl:disjointWith, are left out, because no answer grows by them.
/// </summary>
/// <param name="graph">The statements.</param>
/// <param name="ontology">What ScOWL makes of them.</param>
/// <param name="mapping">Where the things are in the tables.</param>
public sealed class UnusedStatementFinder(OntologyGraph graph, OntologyModel ontology, DatabaseMapping mapping)
{
    private static readonly (string Predicate, string Kind)[] KindsByPredicate =
    [
        (Vocabulary.OwlEquivalentClass, "equivalent classes (owl:equivalentClass)"),
        (Vocabulary.OwlOnProperty, "restrictions (owl:Restriction)"),
        (Vocabulary.OwlUnionOf, "unions of classes (owl:unionOf)"),
        (Vocabulary.OwlDisjointUnionOf, "divided classes (owl:disjointUnionOf)"),
        (Vocabulary.OwlIntersectionOf, "intersections of classes (owl:intersectionOf)"),
        (Vocabulary.OwlOneOf, "lists of the members of a class (owl:oneOf)"),
        (Vocabulary.OwlEquivalentProperty, "equivalent properties (owl:equivalentProperty)"),
        (Vocabulary.OwlInverseOf, "inverse properties (owl:inverseOf)"),
        (Vocabulary.OwlPropertyChainAxiom, "chains of properties (owl:propertyChainAxiom)"),
        (Vocabulary.OwlHasKey, "keys of classes (owl:hasKey)"),
        (Vocabulary.OwlSameAs, "two IRIs for one thing (owl:sameAs)"),
    ];

    private static readonly (string Type, string Kind)[] KindsByType =
    [
        (Vocabulary.OwlSymmetricProperty, "symmetric properties (owl:SymmetricProperty)"),
        (Vocabulary.OwlTransitiveProperty, "transitive properties (owl:TransitiveProperty)"),
        (Vocabulary.OwlReflexiveProperty, "reflexive properties (owl:ReflexiveProperty)"),
    ];

    // What these define is about the ontology itself, and never about a thing in it.
    private static readonly string[] OwnNamespaces =
    [
        "http://www.w3.org/1999/02/22-rdf-syntax-ns#",
        "http://www.w3.org/2000/01/rdf-schema#",
        "http://www.w3.org/2002/07/owl#",
        "http://www.w3.org/ns/r2rml#",
    ];

    private readonly ILookup<RdfTerm, SourcedTriple> _byObject = graph.Triples.ToLookup(sourced => sourced.Triple.Object);

    /// <summary>Finds them.</summary>
    /// <returns>One item for each kind that there is.</returns>
    public IReadOnlyList<UnusedStatements> Find()
    {
        IEnumerable<(string Kind, IEnumerable<SourcedTriple> Statements)> kinds =
        [
            .. KindsByPredicate.Select(item => (item.Kind, graph.With(item.Predicate).Where(sourced => !IsDatatype(sourced.Triple.Subject)))),
            .. KindsByType.Select(item => (item.Kind, ThingsOfType(item.Type))),
            ("the class that rdfs:domain gives to things", UnusedDomains()),
            ("the class that rdfs:range gives to values", UnusedRanges()),
            ("facts about single things that are in the ontology files and not in the database", Facts()),
            ("the files that owl:imports names and that were not given with --ontology", MissingImports()),
        ];
        return kinds
            .Select(item => (item.Kind, Statements: item.Statements.ToArray()))
            .Where(item => item.Statements.Length > 0)
            .Select(item => new UnusedStatements(item.Kind, item.Statements.Length, NameSubject(item.Statements[0]), item.Statements[0].Origin))
            .ToArray();
    }

    private IEnumerable<SourcedTriple> ThingsOfType(string type) =>
        graph.With(Vocabulary.RdfType).Where(sourced => sourced.Triple.Object is Iri iri && iri.Value == type);

    private bool IsDatatype(RdfTerm subject) => IsOfType(subject, Vocabulary.RdfsDatatype);

    private bool IsOfType(RdfTerm subject, string type) =>
        graph.About(subject, Vocabulary.RdfType).Any(sourced => sourced.Triple.Object is Iri iri && iri.Value == type);

    private IEnumerable<SourcedTriple> UnusedDomains() => mapping.Tables
        .SelectMany(table => table.Properties.SelectMany(link => ClassesFrom(Vocabulary.RdfsDomain, link.Property, table.Subject)))
        .Distinct();

    private IEnumerable<SourcedTriple> UnusedRanges() => mapping.Tables
        .SelectMany(table => table.Properties)
        .SelectMany(link => TemplateOf(link.Value) is IriTemplate values ? ClassesFrom(Vocabulary.RdfsRange, link.Property, values) : [])
        .Distinct();

    // The statements that put these things in a class in which no table puts them.
    private IEnumerable<SourcedTriple> ClassesFrom(string predicate, string property, IriTemplate things)
    {
        HashSet<string> known = mapping.Tables
            .Where(table => table.Subject.HasSameShapeAs(things))
            .SelectMany(table => table.Classes)
            .SelectMany(ontology.ClassAndParentsOf)
            .ToHashSet();
        return ontology.PropertyAndParentsOf(property)
            .SelectMany(item => graph.About(new Iri(item), predicate))
            .Where(sourced => sourced.Triple.Object is Iri iri && !IsOwn(iri.Value) && !known.Contains(iri.Value));
    }

    private IriTemplate? TemplateOf(ValueMap value) => value switch
    {
        TemplateValue template => template.Template,
        LinkValue link => mapping.Find(link.ParentId).Subject,
        ConstantValue { Term: Iri iri } => IriTemplate.Always(iri.Value),
        _ => null,
    };

    private IEnumerable<SourcedTriple> Facts()
    {
        HashSet<string> classes = [.. ontology.Classes.Select(item => item.Iri), .. mapping.Tables.SelectMany(table => table.Classes)];
        HashSet<string> properties = [.. ontology.Properties.Select(item => item.Iri), .. mapping.Tables.SelectMany(table => table.Properties).Select(link => link.Property)];
        classes.RemoveWhere(IsOwn);
        properties.RemoveWhere(iri => IsOwn(iri) || IsOfType(new Iri(iri), Vocabulary.OwlAnnotationProperty));
        return graph.Triples.Where(sourced => sourced.Triple.Predicate.Value == Vocabulary.RdfType
            ? sourced.Triple.Object is Iri type && classes.Contains(type.Value)
            : properties.Contains(sourced.Triple.Predicate.Value));
    }

    private IEnumerable<SourcedTriple> MissingImports() =>
        graph.With(Vocabulary.OwlImports).Where(sourced => !IsOfType(sourced.Triple.Object, Vocabulary.OwlOntology));

    private static bool IsOwn(string iri) => OwnNamespaces.Any(start => iri.StartsWith(start, StringComparison.Ordinal));

    // Something without a name is described by the thing with a name that it is part of.
    private string NameSubject(SourcedTriple statement)
    {
        RdfTerm subject = statement.Triple.Subject;
        HashSet<RdfTerm> seen = [];
        while (subject is BlankNode && seen.Add(subject) && _byObject[subject].FirstOrDefault() is SourcedTriple whole)
        {
            subject = whole.Triple.Subject;
        }

        return subject is BlankNode ? "something without a name" : subject.ToString();
    }
}
