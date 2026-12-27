using ScOWL.Databases.Abstractions;
using ScOWL.Mapping;
using ScOWL.Ontology;
using ScOWL.Query;
using ScOWL.Rdf;

namespace ScOWL.Databases;

/// <summary>
/// Asks many random questions, and compares ScOWL's answers with those of <see cref="StandardAnswers"/>. A provider's
/// tests link this file and add a class that derives from it.
/// </summary>
public abstract class RandomQuestionContractTests
{
    private const string Example = "http://example.com/";

    private const string Tables = """
        ex:S rr:logicalTable [ rr:tableName "Store" ] ; rr:subjectMap [ rr:template "x:/{Id}" ; rr:class ex:Store ] ;
            rr:predicateObjectMap [ rr:predicate ex:size ; rr:objectMap [ rr:column "Size" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate ex:note ; rr:objectMap [ rr:column "Note" ; rr:datatype xsd:string ] ] ,
                [ rr:predicate ex:owner ; rr:objectMap [ rr:template "x:/{Owner}" ] ] .
        ex:P rr:logicalTable [ rr:tableName "Person" ] ; rr:subjectMap [ rr:template "x:/{Id}" ; rr:class ex:Person ] ;
            rr:predicateObjectMap [ rr:predicate ex:note ; rr:objectMap [ rr:column "Note" ; rr:datatype xsd:string ] ] ,
                [ rr:predicate ex:size ; rr:objectMap [ rr:column "Age" ; rr:datatype xsd:integer ] ] .
        """;

    // Number 3 is both a store and a person, and some values are missing.
    private static readonly (int Id, int? Size, string? Note, int? Owner)[] Stores = [(1, 1, "a", 4), (2, 2, null, 3), (3, null, "b", 3), (5, 2, "a", null)];
    private static readonly (int Id, string? Note, int? Age)[] People = [(3, "b", 1), (4, null, 2), (6, "c", null)];

    private readonly Random _random = new(20251227);

    /// <summary>Gets the SQL that creates the two tables and fills them.</summary>
    protected static IReadOnlyList<string> Statements { get; } =
    [
        "CREATE TABLE Store (Id INTEGER, Size INTEGER, Note VARCHAR(10), Owner INTEGER)",
        "CREATE TABLE Person (Id INTEGER, Note VARCHAR(10), Age INTEGER)",
        $"INSERT INTO Store VALUES {string.Join(',', Stores.Select(row => $"({row.Id},{Sql(row.Size)},{Sql(row.Note)},{Sql(row.Owner)})"))}",
        $"INSERT INTO Person VALUES {string.Join(',', People.Select(row => $"({row.Id},{Sql(row.Note)},{Sql(row.Age)})"))}",
    ];

    /// <summary>Gets how many questions to ask.</summary>
    protected virtual int Questions => 6_000;

    /// <summary>Connects to a database in which <see cref="Statements"/> have run.</summary>
    /// <returns>The session.</returns>
    protected abstract IDatabaseSession Open();

    [TestMethod]
    public void Answer_RandomQuestions_AgreesWithTheStandard()
    {
        OntologyGraph graph = OntologyText.Merge(Tables);
        QuestionPlanner planner = new(OntologyModel.Build(graph), R2rmlReader.Read(graph));
        StandardAnswers standard = new(CreateTriples());
        using IDatabaseSession session = Open();
        int answered = 0;
        int withMatches = 0;

        for (int number = 0; number < Questions; number++)
        {
            Group where = CreateGroup(depth: 0);
            Question question = new(where.Variables(), [], [], false, where, [], [], 0, null);
            QuestionPlan plan;
            try
            {
                plan = planner.Plan(question);
            }
            catch (QuestionException)
            {
                continue;
            }

            string[] actual = QuestionAnswerer.Answer(plan, session, CancellationToken.None)
                .Select(answer => string.Join(' ', answer.Select(term => term?.ToString() ?? "-")))
                .Order(StringComparer.Ordinal)
                .ToArray();
            string[] expected = standard.Answer(where)
                .Select(match => string.Join(' ', question.Variables.Select(name => match.GetValueOrDefault(name)?.ToString() ?? "-")))
                .Order(StringComparer.Ordinal)
                .ToArray();

            Assert.IsTrue(
                expected.SequenceEqual(actual),
                $"Question {number}: {Write(where)}\nVariables: {string.Join(' ', question.Variables)}\nExpected:\n{string.Join('\n', expected)}\nActual:\n{string.Join('\n', actual)}");
            answered++;
            withMatches += expected.Length > 0 ? 1 : 0;
        }

        Console.WriteLine($"{answered} of {Questions} questions were answered, {withMatches} of them with matches. The others were refused.");
        Assert.IsGreaterThan(Questions / 2, answered);
        Assert.IsGreaterThan(Questions / 4, withMatches);
    }

    private static string Sql(object? value) => value is null ? "NULL" : $"'{value}'";

    private static Triple[] CreateTriples()
    {
        IEnumerable<(int Id, string Property, RdfTerm? Value)> facts =
        [
            .. Stores.SelectMany(row => new (int, string, RdfTerm?)[]
            {
                (row.Id, Vocabulary.RdfType, new Iri(Example + "Store")), (row.Id, Example + "size", Number(row.Size)),
                (row.Id, Example + "note", Text(row.Note)), (row.Id, Example + "owner", row.Owner is null ? null : new Iri($"x:/{row.Owner}")),
            }),
            .. People.SelectMany(row => new (int, string, RdfTerm?)[]
            {
                (row.Id, Vocabulary.RdfType, new Iri(Example + "Person")), (row.Id, Example + "note", Text(row.Note)), (row.Id, Example + "size", Number(row.Age)),
            }),
        ];
        return facts
            .Where(fact => fact.Value is not null)
            .Select(fact => new Triple(new Iri($"x:/{fact.Id}"), new Iri(fact.Property), fact.Value!, 1))
            .Distinct()
            .ToArray();
    }

    private static Literal? Number(int? value) => value is null ? null : new Literal($"{value}", Vocabulary.XsdInteger);

    private static Literal? Text(string? value) => value is null ? null : new Literal(value);

    private static string Write(Group group) =>
        $"{{ {string.Join(" . ", group.Elements.Select(Write).Concat(group.Filters.Select(Write)))} }}";

    private static string Write(object part) => part switch
    {
        Pattern pattern => $"{Write(pattern.Subject)} {OntologyModel.LastPartOf(pattern.Predicate)} {Write(pattern.Object)}",
        Optional optional => $"OPTIONAL {Write(optional.Group)}",
        Alternatives alternatives => string.Join(" UNION ", alternatives.Branches.Select(Write)),
        NotExists absent => $"FILTER NOT EXISTS {Write(absent.Group)}",
        Filter filter => $"FILTER({Write(filter.Left)} {filter.Operator} {Write(filter.Right)})",
        Variable variable => $"?{variable.Name}",
        Known known => $"{known.Term}",
        _ => $"{part}",
    };

    private Group CreateGroup(int depth)
    {
        List<GroupElement> elements = [CreatePattern()];
        List<MatchCondition> filters = [];
        int more = _random.Next(3);
        for (int count = 0; count < more; count++)
        {
            int kind = depth < 3 ? _random.Next(10) : 0;
            elements.Insert(_random.Next(elements.Count + 1), kind switch
            {
                < 4 => CreatePattern(),
                < 8 => new Optional(CreateGroup(depth + 1)),
                _ => new Alternatives([.. Enumerable.Range(0, _random.Next(1, 4)).Select(_ => CreateGroup(depth + 1))]),
            });
        }

        // An OPTIONAL at the very start has nothing to add to, which says the same as leaving the word out.
        while (elements[0] is Optional)
        {
            elements = [.. elements.Skip(1), elements[0]];
        }

        if (_random.Next(4) == 0)
        {
            filters.Add(new Filter(CreateVariable(), (ComparisonOperator)_random.Next(6), _random.Next(2) == 0 ? CreateVariable() : CreateKnown()));
        }

        if (depth < 2 && _random.Next(5) == 0)
        {
            filters.Add(new NotExists(CreateGroup(depth + 1)));
        }

        return new Group(elements, filters);
    }

    private Pattern CreatePattern()
    {
        QuestionTerm subject = _random.Next(8) == 0 ? new Known(new Iri($"x:/{_random.Next(1, 7)}")) : CreateVariable();
        return _random.Next(5) switch
        {
            0 => new Pattern(subject, Vocabulary.RdfType, new Known(new Iri(Example + (_random.Next(2) == 0 ? "Store" : "Person")))),
            1 => new Pattern(subject, Example + "size", CreateObject()),
            2 => new Pattern(subject, Example + "note", CreateObject()),
            _ => new Pattern(subject, Example + "owner", CreateObject()),
        };
    }

    private QuestionTerm CreateObject() => _random.Next(8) == 0 ? CreateKnown() : CreateVariable();

    private Variable CreateVariable() => new("abcde"[_random.Next(5)].ToString());

    private Known CreateKnown() => new(_random.Next(3) switch
    {
        0 => new Literal($"{_random.Next(1, 3)}", Vocabulary.XsdInteger),
        1 => new Literal("ab"[_random.Next(2)].ToString()),
        _ => new Iri($"x:/{_random.Next(1, 7)}"),
    });
}
