using ScOWL.Rdf;
using ScOWL.Rdf.Syntax;

namespace ScOWL.Formats.Turtle;

/// <summary>Turns one Turtle text into statements.</summary>
internal sealed class TurtleParser(string text, string baseIri, string sourceName)
{
    // Deeper nesting than anybody writes; without a limit, a hostile file could end the process.
    private const int DeepestNesting = 200;

    private static readonly Iri Type = new(Vocabulary.RdfType);
    private static readonly Iri First = new(Vocabulary.RdfFirst);
    private static readonly Iri Rest = new(Vocabulary.RdfRest);
    private static readonly Iri Nil = new(Vocabulary.RdfNil);

    private readonly TermScanner _scanner = new(text, baseIri, (line, column, problem) => new RdfFormatException(sourceName, line, column, problem));
    private readonly List<Triple> _triples = [];
    private int _unnamedNodes;
    private int _nesting;

    internal List<Triple> ReadAll()
    {
        while (!_scanner.IsAtEnd)
        {
            ReadStatement();
        }

        return _triples;
    }

    private void ReadStatement()
    {
        if (_scanner.TryTake("@prefix"))
        {
            _scanner.ReadPrefixDeclaration();
            _scanner.Take(".");
        }
        else if (_scanner.TryTake("@base"))
        {
            _scanner.ReadBaseDeclaration();
            _scanner.Take(".");
        }
        else if (_scanner.TryTakeKeyword("PREFIX"))
        {
            _scanner.ReadPrefixDeclaration();
        }
        else if (_scanner.TryTakeKeyword("BASE"))
        {
            _scanner.ReadBaseDeclaration();
        }
        else
        {
            ReadTriples();
            _scanner.Take(".");
        }
    }

    private void ReadTriples()
    {
        bool startsWithBrackets = _scanner.Next == '[';
        RdfTerm subject = ReadThing();
        bool isCompleteAlready = startsWithBrackets && _scanner.Next == '.';
        if (!isCompleteAlready)
        {
            ReadPredicatesAndObjects(subject);
        }
    }

    private void ReadPredicatesAndObjects(RdfTerm subject)
    {
        do
        {
            // Turtle allows a ';' with nothing after it.
            if (_scanner.Next is ';' or '.' or ']')
            {
                continue;
            }

            Iri predicate = _scanner.TryTakeTypeKeyword() ? Type : _scanner.ReadIri();
            do
            {
                int line = _scanner.Line;
                RdfTerm value = _scanner.IsAtLiteral ? _scanner.ReadLiteral() : ReadThing();
                _triples.Add(new Triple(subject, predicate, value, line));
            }
            while (_scanner.TryTake(","));
        }
        while (_scanner.TryTake(";"));
    }

    private RdfTerm ReadThing()
    {
        if (++_nesting > DeepestNesting)
        {
            throw _scanner.Error($"brackets are nested more than {DeepestNesting} deep.");
        }

        RdfTerm thing = _scanner.Next switch
        {
            '[' => ReadBracketedNode(),
            '(' => ReadList(),
            '_' => _scanner.ReadBlankNode(),
            _ => _scanner.ReadIri(),
        };
        _nesting--;
        return thing;
    }

    private BlankNode ReadBracketedNode()
    {
        _scanner.Take("[");
        BlankNode node = CreateUnnamedNode();
        if (_scanner.Next != ']')
        {
            ReadPredicatesAndObjects(node);
        }

        _scanner.Take("]");
        return node;
    }

    private RdfTerm ReadList()
    {
        _scanner.Take("(");
        List<(RdfTerm Item, int Line)> items = [];
        while (!_scanner.TryTake(")"))
        {
            int line = _scanner.Line;
            items.Add((_scanner.IsAtLiteral ? _scanner.ReadLiteral() : ReadThing(), line));
        }

        RdfTerm rest = Nil;
        foreach ((RdfTerm item, int line) in Enumerable.Reverse(items))
        {
            BlankNode node = CreateUnnamedNode();
            _triples.Add(new Triple(node, First, item, line));
            _triples.Add(new Triple(node, Rest, rest, line));
            rest = node;
        }

        return rest;
    }

    // The space keeps these apart from every label a file can hold.
    private BlankNode CreateUnnamedNode() => new($" {++_unnamedNodes}");
}
