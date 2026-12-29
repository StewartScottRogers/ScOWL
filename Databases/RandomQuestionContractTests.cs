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
                [ rr:predicate ex:motto ; rr:objectMap [ rr:column "Note" ; rr:language "en" ] ] ,
                [ rr:predicate ex:owner ; rr:objectMap [ rr:template "x:/{Owner}" ] ] .
        ex:P rr:logicalTable [ rr:tableName "Person" ] ; rr:subjectMap [ rr:template "x:/{Id}" ; rr:class ex:Person ] ;
            rr:predicateObjectMap [ rr:predicate ex:note ; rr:objectMap [ rr:column "Note" ; rr:datatype xsd:string ] ] ,
                [ rr:predicate ex:size ; rr:objectMap [ rr:column "Age" ; rr:datatype xsd:integer ] ] .
        """;

    // Number 3 is both a store and a person, and some values are missing.
    private static readonly (int Id, int? Size, string? Note, int? Owner)[] Stores = [(1, 1, "a", 4), (2, 2, null, 3), (3, null, "b", 3), (5, 2, "a", null)];
    private static readonly (int Id, string? Note, int? Age)[] People = [(3, "b", 1), (4, null, 2), (6, "Ab", null)];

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

            string[] expected;
            try
            {
                expected = standard.Answer(where)
                    .Select(match => string.Join(' ', question.Variables.Select(name => Show(match.GetValueOrDefault(name)))))
                    .Order(StringComparer.Ordinal)
                    .ToArray();
            }
            catch (InexactAnswerException)
            {
                continue;
            }

            string[] actual = QuestionAnswerer.Answer(plan, session, CancellationToken.None)
                .Select(answer => string.Join(' ', answer.Select(Show)))
                .Order(StringComparer.Ordinal)
                .ToArray();

            Assert.IsTrue(
                expected.SequenceEqual(actual),
                $"Question {number}: {Write(where)}\nVariables: {string.Join(' ', question.Variables)}\nExpected:\n{string.Join('\n', expected)}\nActual:\n{string.Join('\n', actual)}");
            answered++;
            withMatches += expected.Length > 0 ? 1 : 0;
        }

        Console.WriteLine($"{answered} of {Questions} questions were answered, {withMatches} of them with matches. The others were refused, or have endless digits.");
        Assert.IsGreaterThan(Questions / 2, answered);
        Assert.IsGreaterThan(Questions / 4, withMatches);
    }

    private static string Show(RdfTerm? term) => term switch
    {
        null => "-",
        Literal { Language: string language } => $"{term}@{language}",
        Literal { Datatype: not Vocabulary.XsdString } value => $"{value}^^{OntologyModel.LastPartOf(value.Datatype)}",
        _ => $"{term}",
    };

    private static string Sql(object? value) => value is null ? "NULL" : $"'{value}'";

    private static Triple[] CreateTriples()
    {
        IEnumerable<(int Id, string Property, RdfTerm? Value)> facts =
        [
            .. Stores.SelectMany(row => new (int, string, RdfTerm?)[]
            {
                (row.Id, Vocabulary.RdfType, new Iri(Example + "Store")), (row.Id, Example + "size", Number(row.Size)),
                (row.Id, Example + "note", Text(row.Note)), (row.Id, Example + "motto", row.Note is null ? null : new Literal(row.Note, Vocabulary.RdfLangString, "en")), (row.Id, Example + "owner", row.Owner is null ? null : new Iri($"x:/{row.Owner}")),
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
        Minus minus => $"MINUS {Write(minus.Group)}",
        ValueList values => $"VALUES ({string.Join(' ', values.Names.Select(name => $"?{name}"))}) {{ {string.Join(' ', values.Rows.Select(row => $"({string.Join(' ', row.Select(term => term is null ? "UNDEF" : Write(new Known(term))))})"))} }}",
        Alternatives alternatives => string.Join(" UNION ", alternatives.Branches.Select(Write)),
        NotExists absent => $"FILTER NOT EXISTS {Write(absent.Group)}",
        Assignment assignment => $"BIND({Write(assignment.Value)} AS ?{assignment.Variable})",
        Filter filter => $"FILTER({Write(filter.Expression)})",
        TermExpression term => Write(term.Term),
        ComparisonExpression comparison => $"{Write(comparison.Left)} {comparison.Operator} {Write(comparison.Right)}",
        ArithmeticExpression arithmetic => $"({Write(arithmetic.Left)} {arithmetic.Operator} {Write(arithmetic.Right)})",
        AndExpression and => $"({string.Join(" && ", and.Parts.Select(Write))})",
        OrExpression or => $"({string.Join(" || ", or.Parts.Select(Write))})",
        NotExpression not => $"!({Write(not.Part)})",
        FunctionExpression function => $"{function.Function}({string.Join(", ", function.Arguments.Select(Write))})",
        Variable variable => $"?{variable.Name}",
        Known known => known.Term is Literal { Language: string language } ? $"{known.Term}@{language}" : $"{known.Term}",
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

        if (depth < 2 && _random.Next(5) == 0)
        {
            elements.Insert(_random.Next(elements.Count + 1), new Minus(CreateGroup(depth + 1)));
        }

        if (_random.Next(6) == 0)
        {
            elements.Insert(_random.Next(elements.Count + 1), CreateValueList());
        }

        if (_random.Next(4) == 0)
        {
            int place = _random.Next(1, elements.Count + 1);
            string[] before = [.. elements.Take(place).SelectMany(element => element.Variables())];
            string target = _random.Next(8) == 0 ? CreateVariable().Name : $"new{_random.Next(20)}";
            elements.Insert(place, new Assignment(target, CreateValue(depth: 0, before)));
        }

        if (_random.Next(3) == 0)
        {
            filters.Add(new Filter(CreateCondition(depth: 0, [.. elements.SelectMany(element => element.Variables())])));
        }

        if (depth < 2 && _random.Next(5) == 0)
        {
            filters.Add(new NotExists(CreateGroup(depth + 1)));
        }

        return new Group(elements, filters);
    }

    // Few values, so that a row is often there twice.
    private ValueList CreateValueList()
    {
        string[] names = [.. Enumerable.Range(0, _random.Next(1, 3)).Select(_ => CreateVariable().Name).Distinct()];
        return new ValueList(names, [.. Enumerable.Range(0, _random.Next(1, 6)).Select(_ => names.Select(_ => _random.Next(4) == 0 ? null : CreateKnown().Term).ToArray())]);
    }

    private Pattern CreatePattern()
    {
        QuestionTerm subject = _random.Next(8) == 0 ? new Known(new Iri($"x:/{_random.Next(1, 7)}")) : CreateVariable();
        return _random.Next(7) switch
        {
            6 => new Pattern(subject, Example + "size", CreateObject()),
            0 => new Pattern(subject, Vocabulary.RdfType, new Known(new Iri(Example + (_random.Next(2) == 0 ? "Store" : "Person")))),
            1 => new Pattern(subject, Example + "size", CreateObject()),
            2 => new Pattern(subject, Example + "note", CreateObject()),
            3 => new Pattern(subject, Example + "motto", CreateObject()),
            _ => new Pattern(subject, Example + "owner", CreateObject()),
        };
    }

    private Expression CreateCondition(int depth, string[] near)
    {
        int kind = _random.Next(depth < 2 ? 12 : 7);
        return kind switch
        {
            < 4 => new ComparisonExpression(CreateValue(depth, near), (ComparisonOperator)_random.Next(6), CreateValue(depth, near)),
            < 6 => new FunctionExpression(QuestionFunction.Contains + _random.Next(3), [CreateValue(depth, near), CreateValue(depth, near)]),
            6 => new FunctionExpression(QuestionFunction.HasValue, [new TermExpression(CreateVariable(near))]),
            < 9 => new OrExpression([CreateCondition(depth + 1, near), CreateCondition(depth + 1, near)]),
            9 => new AndExpression([CreateCondition(depth + 1, near), CreateCondition(depth + 1, near)]),
            _ => new NotExpression(CreateCondition(depth + 1, near)),
        };
    }

    // Mostly over numbers. Often by a number less one, so that a division by zero is in some rows and not in others.
    private Expression CreateArithmetic(int depth, string[] near)
    {
        Expression left = CreateNumber(depth, near);
        Expression right = CreateNumber(depth, near);
        ArithmeticExpression lessOne = new(right, ArithmeticOperator.Subtract, new TermExpression(new Known(new Literal("1", Vocabulary.XsdInteger))));
        return new ArithmeticExpression(left, (ArithmeticOperator)_random.Next(4), _random.Next(3) == 0 ? lessOne : right);
    }

    private Expression CreateNumber(int depth, string[] near) => _random.Next(6) switch
    {
        0 => CreateValue(depth + 1, near),
        1 => new TermExpression(new Known(new Literal(new[] { "0.5", "1.25", "2.0" }[_random.Next(3)], Vocabulary.XsdDecimal))),
        2 => new TermExpression(new Known(new Literal($"{_random.Next(-1, 4)}", Vocabulary.XsdInteger))),
        _ => new TermExpression(new Variable(near.FirstOrDefault(name => _random.Next(2) == 0) ?? CreateVariable(near).Name)),
    };

    private Expression CreateValue(int depth, string[] near)
    {
        int kind = _random.Next(depth < 2 ? 12 : 7);
        return depth < 2 && _random.Next(6) == 0 ? CreateArithmetic(depth, near) : kind switch
        {
            < 4 => new TermExpression(CreateVariable(near)),
            < 7 => new TermExpression(CreateKnown()),
            < 11 => new FunctionExpression(QuestionFunction.LowerCase + _random.Next(4), [CreateValue(depth + 1, near)]),
            _ => new FunctionExpression(QuestionFunction.Concatenate, [CreateValue(depth + 1, near), CreateValue(depth + 1, near)]),
        };
    }

    private QuestionTerm CreateObject() => _random.Next(8) == 0 ? CreateKnown() : CreateVariable();

    private Variable CreateVariable() => new("abcde"[_random.Next(5)].ToString());

    // Mostly a variable that the expression can see. Now and then another one, which must be refused or have no value.
    private Variable CreateVariable(string[] near) =>
        near.Length == 0 || _random.Next(12) == 0 ? CreateVariable() : new Variable(near[_random.Next(near.Length)]);

    private Known CreateKnown() => new(_random.Next(4) switch
    {
        0 => new Literal($"{_random.Next(1, 3)}", Vocabulary.XsdInteger),
        1 => new Literal(new[] { "a", "b", "B", "Ab", string.Empty }[_random.Next(5)]),
        2 => new Literal("ab"[_random.Next(2)].ToString(), Vocabulary.RdfLangString, "en"),
        _ => new Iri($"x:/{_random.Next(1, 7)}"),
    });
}
