using ScOWL.Foundation;
using ScOWL.Rdf;

namespace ScOWL.Ontology;

/// <summary>Every statement of every file, merged. It never changes, so any number of callers can share it.</summary>
public sealed class OntologyGraph
{
    private readonly ILookup<RdfTerm, SourcedTriple> _bySubject;
    private readonly ILookup<Iri, SourcedTriple> _byPredicate;

    private OntologyGraph(IReadOnlyList<SourcedTriple> triples)
    {
        Triples = triples;
        _bySubject = triples.ToLookup(sourced => sourced.Triple.Subject);
        _byPredicate = triples.ToLookup(sourced => sourced.Triple.Predicate);
    }

    /// <summary>Gets every statement, once each, in the order of the files.</summary>
    public IReadOnlyList<SourcedTriple> Triples { get; }

    /// <summary>Reads and merges files. The order of the files makes no difference to the meaning.</summary>
    /// <param name="sources">The files.</param>
    /// <param name="readers">The formats that can be read.</param>
    /// <returns>The merged statements.</returns>
    public static OntologyGraph Load(IReadOnlyList<OntologySource> sources, IReadOnlyList<IRdfReader> readers)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(readers);

        IEnumerable<SourcedTriple> merged = sources
            .SelectMany((source, fileNumber) => ReadSource(source, fileNumber, readers))
            .DistinctBy(sourced => (sourced.Triple.Subject, sourced.Triple.Predicate, sourced.Triple.Object));
        return new OntologyGraph([.. merged]);
    }

    /// <summary>Finds what is said about a subject.</summary>
    /// <param name="subject">The subject.</param>
    /// <returns>Its statements.</returns>
    public IEnumerable<SourcedTriple> About(RdfTerm subject) => _bySubject[subject];

    /// <summary>Finds the statements about a subject with one predicate.</summary>
    /// <param name="subject">The subject.</param>
    /// <param name="predicate">The predicate's IRI.</param>
    /// <returns>The statements.</returns>
    public IEnumerable<SourcedTriple> About(RdfTerm subject, string predicate) =>
        _bySubject[subject].Where(sourced => sourced.Triple.Predicate.Value == predicate);

    /// <summary>Finds every statement with one predicate.</summary>
    /// <param name="predicate">The predicate's IRI.</param>
    /// <returns>The statements.</returns>
    public IEnumerable<SourcedTriple> With(string predicate) => _byPredicate[new Iri(predicate)];

    private static IEnumerable<SourcedTriple> ReadSource(OntologySource source, int fileNumber, IReadOnlyList<IRdfReader> readers)
    {
        string extension = Path.GetExtension(source.Name).ToLowerInvariant();
        IRdfReader? reader = readers.FirstOrDefault(candidate => candidate.FileExtensions.Contains(extension));
        if (reader is null)
        {
            string supported = string.Join(", ", readers.Select(candidate => $"{candidate.Name} ({string.Join(' ', candidate.FileExtensions)})"));
            throw new ScOWLException($"{source.Name}: no reader for '{extension}' files. Supported formats: {supported}.");
        }

        using TextReader text = source.Open();
        foreach (Triple triple in reader.Read(text, source.BaseIri, source.Name))
        {
            yield return new SourcedTriple(
                triple with { Subject = Localise(triple.Subject, fileNumber), Object = Localise(triple.Object, fileNumber) },
                source.Name);
        }
    }

    // _:x in one file is not _:x in another.
    private static RdfTerm Localise(RdfTerm term, int fileNumber) =>
        term is BlankNode node ? new BlankNode($"{fileNumber}/{node.Label}") : term;
}
