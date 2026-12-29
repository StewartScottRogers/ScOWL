using ScOWL.Rdf;

namespace ScOWL.Formats.OwlXml;

/// <summary>The IRIs that OWL's elements turn into.</summary>
internal static class OwlTerms
{
    internal const string Owl = "http://www.w3.org/2002/07/owl#";
    internal const string Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";
    internal const string Rdfs = "http://www.w3.org/2000/01/rdf-schema#";
    internal const string Xsd = "http://www.w3.org/2001/XMLSchema#";
    internal const string NonNegativeInteger = Xsd + "nonNegativeInteger";
    internal const string PlainLiteral = Rdf + "PlainLiteral";

    internal static readonly Iri Type = new(Vocabulary.RdfType);
    internal static readonly Iri Class = new(Vocabulary.OwlClass);
    internal static readonly Iri Datatype = new(Rdfs + "Datatype");
    internal static readonly Iri SubClassOf = new(Vocabulary.RdfsSubClassOf);
    internal static readonly Iri SubPropertyOf = new(Vocabulary.RdfsSubPropertyOf);
    internal static readonly Iri Domain = new(Vocabulary.RdfsDomain);
    internal static readonly Iri Range = new(Vocabulary.RdfsRange);

    internal static Iri InOwl(string name) => new(Owl + name);
}
