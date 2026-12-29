using System.Xml;
using System.Xml.Linq;
using ScOWL.Rdf;

namespace ScOWL.Formats.OwlXml;

/// <summary>The statements found so far in one file.</summary>
internal sealed class Statements
{
    private readonly List<Triple> _triples = [];
    private int _unnamedNodes;

    internal IReadOnlyList<Triple> All => _triples;

    internal void Add(RdfTerm subject, Iri predicate, RdfTerm value, XElement place) =>
        _triples.Add(new Triple(subject, predicate, value, ((IXmlLineInfo)place).LineNumber));

    // The space keeps these apart from every label a file can hold.
    internal BlankNode CreateUnnamedNode() => new($" {++_unnamedNodes}");

    internal BlankNode CreateUnnamedNode(Iri type, XElement place)
    {
        BlankNode node = CreateUnnamedNode();
        Add(node, OwlTerms.Type, type, place);
        return node;
    }

    internal RdfTerm AddList(IReadOnlyList<RdfTerm> items, XElement place)
    {
        RdfTerm rest = new Iri(Vocabulary.RdfNil);
        foreach (RdfTerm item in items.Reverse())
        {
            BlankNode node = CreateUnnamedNode();
            Add(node, new Iri(Vocabulary.RdfFirst), item, place);
            Add(node, new Iri(Vocabulary.RdfRest), rest, place);
            rest = node;
        }

        return rest;
    }
}
