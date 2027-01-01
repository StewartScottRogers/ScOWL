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

    // Words that only the ontology knows. near is its own inverse, so a statement of owner says it in both directions.
    private const string Meaning = """
        ex:Shop owl:equivalentClass ex:Store .
        ex:label owl:equivalentProperty ex:note .
        ex:owns owl:inverseOf ex:owner .
        ex:owner rdfs:subPropertyOf ex:near .
        ex:near owl:inverseOf ex:near .
        ex:opened rdfs:domain ex:Keeper .
        ex:owns rdfs:domain ex:Keeper .
        ex:owner rdfs:range ex:Holder .
        """;

    private const string Tables = """
        ex:S rr:logicalTable [ rr:tableName "Store" ] ; rr:subjectMap [ rr:template "x:/{Id}" ; rr:class ex:Store ] ;
            rr:predicateObjectMap [ rr:predicate ex:size ; rr:objectMap [ rr:column "Size" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate ex:note ; rr:objectMap [ rr:column "Note" ; rr:datatype xsd:string ] ] ,
                [ rr:predicate ex:opened ; rr:objectMap [ rr:column "Opened" ; rr:datatype xsd:date ] ] ,
                [ rr:predicate ex:motto ; rr:objectMap [ rr:column "Note" ; rr:language "en" ] ] ,
                [ rr:predicate ex:owner ; rr:objectMap [ rr:template "x:/{Owner}" ] ] .
        ex:P rr:logicalTable [ rr:tableName "Person" ] ; rr:subjectMap [ rr:template "x:/{Id}" ; rr:class ex:Person ] ;
            rr:predicateObjectMap [ rr:predicate ex:note ; rr:objectMap [ rr:column "Note" ; rr:datatype xsd:string ] ] ,
                [ rr:predicate ex:size ; rr:objectMap [ rr:column "Age" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate ex:note ; rr:object "b" ] , [ rr:predicate ex:owner ; rr:object <x:/3> ] .
        ex:C rr:logicalTable [ rr:tableName "Store" ] ; rr:subject <x:/3> ;
            rr:predicateObjectMap [ rr:predicateMap [ rr:constant ex:size ] ; rr:objectMap [ rr:column "Size" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate <http://www.w3.org/1999/02/22-rdf-syntax-ns#type> ; rr:object ex:Person ] .
        """;

    // Number 3 is both a store and a person, and some values are missing. The mapping also gives fixed values, and some of
    // those say again what a column says.
    private static readonly (int Id, int? Size, string? Note, int? Owner, string? Opened)[] Stores =
        [(1, 1, "a", 4, "2024-02-29"), (2, 2, null, 3, "2025-01-02"), (3, null, "b", 3, null), (5, 2, "a", null, "2025-12-31")];
    private static readonly (int Id, string? Note, int? Age)[] People = [(3, "b", 1), (4, null, 2), (6, "Ab", null)];

    private readonly Random _random = new(20251227);

    // Whether groups, at any depth, may ask EXISTS. Without it, no random number is spent on that.
    private bool _asksExists;

    // Whether expressions can use REPLACE, CEIL, FLOOR and the conversions. Without it, no random number is spent on that.
    private bool _asksConversions;

    /// <summary>Gets the SQL that creates the two tables and fills them.</summary>
    protected static IReadOnlyList<string> Statements { get; } =
    [
        "CREATE TABLE Store (Id INTEGER, Size INTEGER, Note VARCHAR(10), Owner INTEGER, Opened DATE)",
        "CREATE TABLE Person (Id INTEGER, Note VARCHAR(10), Age INTEGER)",
        $"INSERT INTO Store VALUES {string.Join(',', Stores.Select(row => $"({row.Id},{Sql(row.Size)},{Sql(row.Note)},{Sql(row.Owner)},{Sql(row.Opened)})"))}",
        $"INSERT INTO Person VALUES {string.Join(',', People.Select(row => $"({row.Id},{Sql(row.Note)},{Sql(row.Age)})"))}",
    ];

    /// <summary>Gets how many questions to ask.</summary>
    protected virtual int Questions => 6_000;

    /// <summary>Tells whether the database refused a question only because it is too large. Few may be.</summary>
    /// <param name="exception">What the database said.</param>
    /// <returns>Whether that is why.</returns>
    protected virtual bool IsTooLarge(DatabaseException exception) => false;

    /// <summary>Gets whether the database reads numbers from texts. One that does not must refuse such a question.</summary>
    protected virtual bool ConvertsTexts => true;

    /// <summary>Whether it can also make an xsd:decimal of one.</summary>
    protected virtual bool ConvertsTextsToDecimals => ConvertsTexts;

    /// <summary>Connects to a database in which <see cref="Statements"/> have run.</summary>
    /// <returns>The session.</returns>
    protected abstract IDatabaseSession Open();

    [TestMethod]
    public void Answer_RandomQuestions_AgreesWithTheStandard() =>
        AskRandomQuestions(() => CreateGroup(depth: 0), Questions / 2, Questions / 4);

    // Every one of these asks EXISTS. They are apart from the others, so that those stay as many and as varied as they were.
    // More of these are refused, and fewer have matches, because of the group that each of them adds.
    [TestMethod]
    public void Answer_RandomQuestionsWithExists_AgreesWithTheStandard()
    {
        _asksExists = true;
        AskRandomQuestions(
            () =>
            {
                Group group = CreateGroup(depth: 0);
                bool asksAlready = Write(group).Replace("NOT EXISTS", string.Empty, StringComparison.Ordinal).Contains("EXISTS", StringComparison.Ordinal);
                return asksAlready ? group : group with { Filters = [.. group.Filters, new Filter(CreateTest(depth: 0, [.. group.Variables()]))] };
            },
            Questions / 4,
            Questions / 20);
    }

    // Every one of these gives a variable the result of REPLACE, CEIL, FLOOR or a conversion. They are apart from the others
    // for the same reason. Many are refused, because of what ScOWL cannot be sure of. Their groups are shallow, without MINUS,
    // so that it is the functions that make them large, and not groups that some databases cannot plan.
    [TestMethod]
    public void Answer_RandomQuestionsWithConversions_AgreesWithTheStandard()
    {
        _asksConversions = true;
        AskRandomQuestions(
            () =>
            {
                Group group = CreateGroup(depth: 2);
                return group with { Elements = [.. group.Elements, new Assignment("converted", CreateConversion(1, [.. group.Variables()]))] };
            },
            Questions / 5,
            Questions / 20);
    }

    private bool IsRefusedConversion(DatabaseException exception) =>
        exception.Message.StartsWith("ScOWL cannot convert a text", StringComparison.Ordinal)
        && (!ConvertsTexts || (!ConvertsTextsToDecimals && exception.Message.Contains("to xsd:decimal", StringComparison.Ordinal)));

    private void AskRandomQuestions(Func<Group> create, int fewestAnswered, int fewestWithMatches)
    {
        OntologyGraph graph = OntologyText.Merge(Meaning, Tables);
        QuestionPlanner planner = new(OntologyModel.Build(graph), R2rmlReader.Read(graph));
        StandardAnswers standard = new(CreateTriples());
        using IDatabaseSession session = Open();
        int answered = 0;
        int withMatches = 0;
        int tooLarge = 0;

        for (int number = 0; number < Questions; number++)
        {
            Group where = create();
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

            string[] actual;
            try
            {
                actual = QuestionAnswerer.Answer(plan, session, CancellationToken.None)
                    .Select(answer => string.Join(' ', answer.Select(Show)))
                    .Order(StringComparer.Ordinal)
                    .ToArray();
            }
            catch (DatabaseException exception) when (IsTooLarge(exception))
            {
                tooLarge++;
                continue;
            }
            catch (DatabaseException exception) when (IsRefusedConversion(exception))
            {
                continue;
            }

            Assert.IsTrue(
                expected.SequenceEqual(actual),
                $"Question {number}: {Write(where)}\nVariables: {string.Join(' ', question.Variables)}\nExpected:\n{string.Join('\n', expected)}\nActual:\n{string.Join('\n', actual)}");
            answered++;
            withMatches += expected.Length > 0 ? 1 : 0;
        }

        Console.WriteLine($"{answered} of {Questions} questions were answered, {withMatches} of them with matches. {tooLarge} were too large for the database. The others were refused, or have endless digits.");
        Assert.IsLessThan(Questions / 100, tooLarge);
        Assert.IsGreaterThan(fewestAnswered, answered);
        Assert.IsGreaterThan(fewestWithMatches, withMatches);
    }

    // Paths are written as SPARQL, which ScOWL rewrites. The standard answers follow the paths themselves.
    [TestMethod]
    public void Answer_RandomQuestionsWithPaths_AgreesWithTheStandard()
    {
        OntologyGraph graph = OntologyText.Merge(Meaning, Tables);
        QuestionPlanner planner = new(OntologyModel.Build(graph), R2rmlReader.Read(graph));
        StandardAnswers standard = new(CreateTriples());
        using IDatabaseSession session = Open();
        int answered = 0;
        int withMatches = 0;
        int tooLarge = 0;

        for (int number = 0; number < Questions / 2; number++)
        {
            Group where = CreatePathGroup(depth: 0);
            string text = $"SELECT * {WriteSparql(where)}";
            Question question = SparqlParser.Parse(text);
            CollectionAssert.AreEquivalent(where.Variables().ToArray(), question.Variables.ToArray(), text);
            QuestionPlan plan;
            try
            {
                plan = planner.Plan(question);
            }
            catch (QuestionException)
            {
                continue;
            }

            string[] expected = standard.Answer(where)
                .Select(match => string.Join(' ', question.Variables.Select(name => Show(match.GetValueOrDefault(name)))))
                .Order(StringComparer.Ordinal)
                .ToArray();
            string[] actual;
            try
            {
                actual = QuestionAnswerer.Answer(plan, session, CancellationToken.None)
                    .Select(answer => string.Join(' ', answer.Select(Show)))
                    .Order(StringComparer.Ordinal)
                    .ToArray();
            }
            catch (DatabaseException exception) when (IsTooLarge(exception))
            {
                tooLarge++;
                continue;
            }

            Assert.IsTrue(
                expected.SequenceEqual(actual),
                $"Question {number}: {text}\nVariables: {string.Join(' ', question.Variables)}\nExpected:\n{string.Join('\n', expected)}\nActual:\n{string.Join('\n', actual)}");
            answered++;
            withMatches += expected.Length > 0 ? 1 : 0;
        }

        Console.WriteLine($"{answered} of {Questions / 2} questions with paths were answered, {withMatches} of them with matches. {tooLarge} were too large for the database.");
        Assert.IsLessThan(Questions / 100, tooLarge);
        Assert.IsGreaterThan(Questions / 5, answered);
        Assert.IsGreaterThan(Questions / 20, withMatches);
    }

    // Each row is answered by the tables above, and an answer is there once for each way along the path.
    [TestMethod]
    [DataRow("?s ex:owner/ex:owner ?o", "1 2 3 4 6")]
    [DataRow("?s ex:owner/^ex:owner <x:/3>", "2 3 4 6")]
    [DataRow("?s ^ex:owner <x:/1>", "4")]
    [DataRow("<x:/3> ^ex:owner ?s", "2 3 4 6")]
    [DataRow("?s ^ex:size 1", "")]
    [DataRow("?s ex:owner|ex:near <x:/4>", "1 1 3")]
    [DataRow("?s ex:owner|ex:owner <x:/4>", "1 1")]
    [DataRow("?s ex:near/ex:near <x:/1>", "1 3")]
    [DataRow("?s ex:size/^ex:size <x:/1>", "1 3")]
    [DataRow("?s ex:size/^ex:size <x:/3>", "1 2 3 3 4 5")]
    [DataRow("?s ex:size 1 . <x:/1> ex:owner/ex:owner <x:/3>", "1 3")]
    [DataRow("?s ex:size 1 . <x:/1> (ex:owner|ex:near)/ex:owner <x:/3>", "1 1 3 3")]
    [DataRow("ex:Person ^a ?s", "3 4 6")]
    [DataRow("?s a ex:Store OPTIONAL { ?s ex:owner/ex:owner ?o } FILTER(!BOUND(?o))", "5")]
    [DataRow("?s a ex:Store MINUS { ?s ex:owner|ex:near ?o }", "5")]
    [DataRow("?s a ex:Store FILTER NOT EXISTS { ?s ex:owner/ex:size 1 }", "1 5")]
    public void Answer_Path_GivesTheRows(string where, string expected)
    {
        OntologyGraph graph = OntologyText.Merge(Meaning, Tables);
        QuestionPlanner planner = new(OntologyModel.Build(graph), R2rmlReader.Read(graph));
        Question question = Parse(where);
        using IDatabaseSession session = Open();

        string[] actual = QuestionAnswerer.Answer(planner.Plan(question), session, CancellationToken.None)
            .Select(answer => Show(answer[0]))
            .Order(StringComparer.Ordinal)
            .ToArray();

        CollectionAssert.AreEqual(Things(expected), actual);
    }

    [TestMethod]
    [DataRow("SELECT (COUNT(*) AS ?n) { ?s ex:size/^ex:size <x:/3> }", 6)]
    [DataRow("SELECT (COUNT(?s) AS ?n) { ?s ex:owner|ex:owner <x:/4> }", 2)]
    [DataRow("SELECT (COUNT(DISTINCT ?s) AS ?n) { ?s ex:owner|ex:owner <x:/4> }", 1)]
    public void Answer_CountOverAPath_CountsEachWay(string query, int expected)
    {
        OntologyGraph graph = OntologyText.Merge(Meaning, Tables);
        QuestionPlanner planner = new(OntologyModel.Build(graph), R2rmlReader.Read(graph));
        Question question = SparqlParser.Parse($"PREFIX ex: <{Example}> {query}");
        using IDatabaseSession session = Open();

        RdfTerm? actual = QuestionAnswerer.Answer(planner.Plan(question), session, CancellationToken.None).Single()[0];

        Assert.AreEqual(new Literal($"{expected}", Vocabulary.XsdInteger), actual);
    }

    // The random questions skip what ScOWL refuses, so each word of Meaning is also asked for by itself.
    [TestMethod]
    public void Answer_EachWordThatOnlyTheOntologyKnows_AgreesWithTheStandard()
    {
        OntologyGraph graph = OntologyText.Merge(Meaning, Tables);
        QuestionPlanner planner = new(OntologyModel.Build(graph), R2rmlReader.Read(graph));
        StandardAnswers standard = new(CreateTriples());
        using IDatabaseSession session = Open();
        Variable thing = new("a");
        Pattern[] patterns =
        [
            new Pattern(thing, Vocabulary.RdfType, new Known(new Iri(Example + "Shop"))),
            new Pattern(thing, Vocabulary.RdfType, new Known(new Iri(Example + "Keeper"))),
            new Pattern(thing, Vocabulary.RdfType, new Known(new Iri(Example + "Holder"))),
            new Pattern(thing, Example + "label", new Variable("b")),
            new Pattern(thing, Example + "owns", new Variable("b")),
            new Pattern(thing, Example + "near", new Variable("b")),
        ];

        foreach (Pattern pattern in patterns)
        {
            Group where = new([pattern], []);
            Question question = new(where.Variables(), [], [], false, where, [], [], 0, null);
            string[] expected = standard.Answer(where)
                .Select(match => string.Join(' ', question.Variables.Select(name => Show(match.GetValueOrDefault(name)))))
                .Order(StringComparer.Ordinal)
                .ToArray();

            string[] actual = QuestionAnswerer.Answer(planner.Plan(question), session, CancellationToken.None)
                .Select(answer => string.Join(' ', answer.Select(Show)))
                .Order(StringComparer.Ordinal)
                .ToArray();

            Assert.IsNotEmpty(expected, Write(where));
            CollectionAssert.AreEqual(expected, actual, Write(where));
        }
    }

    // Each row of an expected text is the number of a thing x:/n that is the answer, by the tables above.
    [TestMethod]
    [DataRow("?s a ex:Store FILTER EXISTS { ?s ex:motto ?m }", "1 3 5")]
    [DataRow("?s a ex:Store FILTER(EXISTS { ?s ex:motto ?m })", "1 3 5")]
    [DataRow("?s a ex:Store FILTER(!EXISTS { ?s ex:motto ?m })", "2")]
    [DataRow("?s a ex:Store FILTER(NOT EXISTS { ?s ex:motto ?m })", "2")]
    [DataRow("?s a ex:Store FILTER(!!EXISTS { ?s ex:motto ?m })", "1 3 5")]
    [DataRow("?s a ex:Store FILTER(EXISTS { ?s ex:motto ?m } && EXISTS { ?s ex:owner ?o })", "1 3")]
    [DataRow("?s a ex:Store FILTER(EXISTS { ?s a ex:Person } || !EXISTS { ?s ex:owner ?o })", "3 5")]
    [DataRow("?s a ex:Store FILTER(!(EXISTS { ?s ex:motto ?m } && EXISTS { ?s ex:owner ?o }))", "2 5")]
    [DataRow("?s a ex:Store OPTIONAL { ?s ex:opened ?d } FILTER(EXISTS { ?s a ex:Person } || ?d > \"2025-06-01\"^^xsd:date)", "3 5")]
    [DataRow("?s a ex:Store FILTER(EXISTS { ?s a ex:Person } && ?s != <x:/3>)", "")]
    [DataRow("?s a ex:Store FILTER EXISTS { ?s ex:owner ?o . ?o a ex:Person FILTER EXISTS { ?o ex:size 1 } }", "2 3")]
    [DataRow("?s a ex:Store FILTER EXISTS { ?s ex:motto ?m } FILTER NOT EXISTS { ?s ex:owner ?o }", "5")]
    [DataRow("?s a ex:Store FILTER EXISTS { ?s ex:size 7 }", "")]
    [DataRow("?s a ex:Store OPTIONAL { ?s ex:owner ?o } FILTER EXISTS { ?o a ex:Person }", "1 2 3 5")]
    [DataRow("?s a ex:Store OPTIONAL { ?s ex:size ?e FILTER(?e > 100) } FILTER EXISTS { ?x a ex:Store OPTIONAL { ?x ex:note ?n FILTER(!BOUND(?e)) } }", "1 2 3 5")]
    [DataRow("?s a ex:Store FILTER(!EXISTS { ?s ex:size 7 })", "1 2 3 5")]
    public void Answer_Exists_GivesTheRows(string where, string expected)
    {
        OntologyGraph graph = OntologyText.Merge(Meaning, Tables);
        QuestionPlanner planner = new(OntologyModel.Build(graph), R2rmlReader.Read(graph));
        Question question = Parse(where);
        using IDatabaseSession session = Open();

        string[] actual = QuestionAnswerer.Answer(planner.Plan(question), session, CancellationToken.None)
            .Select(answer => Show(answer[0]))
            .Order(StringComparer.Ordinal)
            .ToArray();
        string[] standard = new StandardAnswers(CreateTriples()).Answer(question.Where)
            .Select(match => Show(match["s"]))
            .Order(StringComparer.Ordinal)
            .ToArray();

        string[] rows = Things(expected);
        CollectionAssert.AreEqual(rows, actual);
        CollectionAssert.AreEqual(rows, standard);
    }

    // Here the planner, coming from outside, would see a value where SPARQL sees none. The numbers are the right answer.
    [TestMethod]
    [DataRow("?s a ex:Store OPTIONAL { ?s ex:size ?e FILTER(?e > 100) } FILTER EXISTS { ?x ex:size ?e . { ?s a ex:Store FILTER(!BOUND(?e)) } }", "1 2 3 5")]
    [DataRow("?s a ex:Store OPTIONAL { ?s ex:size ?e FILTER(?e > 100) } FILTER EXISTS { ?x ex:size ?e . { ?s a ex:Store FILTER EXISTS { ?e a ex:Store } } }", "1 2 3 5")]
    [DataRow("?s a ex:Store OPTIONAL { ?s ex:size ?e FILTER(?e > 100) } FILTER NOT EXISTS { ?x ex:size ?e . { ?s a ex:Store FILTER(BOUND(?e)) } }", "1 2 3 5")]
    [DataRow("?s ex:size ?c . { ?s a ex:Store . VALUES (?c) { (UNDEF) } OPTIONAL { ?s ex:owner ?o FILTER EXISTS { ?c a ex:Holder } } } FILTER(BOUND(?o))", "1 2 3 3")]
    [DataRow("?s ex:size ?c . { ?s a ex:Store . VALUES (?c) { (UNDEF) } OPTIONAL { ?s ex:owner ?o FILTER NOT EXISTS { ?c a ex:Holder } } } FILTER(BOUND(?o))", "")]
    [DataRow("?s ex:size ?c . { ?s a ex:Store . VALUES (?c) { (UNDEF) } OPTIONAL { ?s ex:owner ?o FILTER(BOUND(?c)) } } FILTER(BOUND(?o))", "")]
    public void Answer_ExistsThatCannotBeSure_IsRefused(string where, string standard)
    {
        OntologyGraph graph = OntologyText.Merge(Meaning, Tables);
        QuestionPlanner planner = new(OntologyModel.Build(graph), R2rmlReader.Read(graph));
        Question question = Parse(where);

        string[] right = new StandardAnswers(CreateTriples()).Answer(question.Where)
            .Select(match => Show(match["s"]))
            .Order(StringComparer.Ordinal)
            .ToArray();

        CollectionAssert.AreEqual(Things(standard), right);
        Assert.ThrowsExactly<QuestionException>(() => planner.Plan(question));
    }

    private static Question Parse(string where) =>
        SparqlParser.Parse($"PREFIX ex: <{Example}> PREFIX xsd: <http://www.w3.org/2001/XMLSchema#> SELECT ?s {{ {where} }}");

    private static string[] Things(string ids) => [.. ids.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(id => Show(new Iri($"x:/{id}")))];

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
                (row.Id, Example + "note", Text(row.Note)), (row.Id, Example + "opened", Date(row.Opened)), (row.Id, Example + "motto", row.Note is null ? null : new Literal(row.Note, Vocabulary.RdfLangString, "en")), (row.Id, Example + "owner", row.Owner is null ? null : new Iri($"x:/{row.Owner}")),
            }),
            .. People.SelectMany(row => new (int, string, RdfTerm?)[]
            {
                (row.Id, Vocabulary.RdfType, new Iri(Example + "Person")), (row.Id, Example + "note", Text(row.Note)), (row.Id, Example + "size", Number(row.Age)),
                (row.Id, Example + "note", Text("b")), (row.Id, Example + "owner", new Iri("x:/3")),
            }),
            .. Stores.Select(row => (3, Example + "size", (RdfTerm?)Number(row.Size))),
            (3, Vocabulary.RdfType, new Iri(Example + "Person")),
        ];
        return facts
            .Where(fact => fact.Value is not null)
            .Select(fact => new Triple(new Iri($"x:/{fact.Id}"), new Iri(fact.Property), fact.Value!, 1))
            .SelectMany(Follow)
            .Distinct()
            .ToArray();
    }

    // What Meaning says follows from a statement, written out, so that the evaluator needs to know no OWL.
    private static IEnumerable<Triple> Follow(Triple triple)
    {
        yield return triple;
        switch (triple.Predicate.Value)
        {
            case Vocabulary.RdfType when triple.Object == new Iri(Example + "Store"):
                yield return triple with { Object = new Iri(Example + "Shop") };
                break;
            case Example + "note":
                yield return triple with { Predicate = new Iri(Example + "label") };
                break;
            case Example + "opened":
                yield return new Triple(triple.Subject, new Iri(Vocabulary.RdfType), new Iri(Example + "Keeper"), 1);
                break;
            case Example + "owner":
                yield return new Triple(triple.Object, new Iri(Example + "owns"), triple.Subject, 1);
                yield return new Triple(triple.Object, new Iri(Vocabulary.RdfType), new Iri(Example + "Keeper"), 1);
                yield return new Triple(triple.Object, new Iri(Vocabulary.RdfType), new Iri(Example + "Holder"), 1);
                yield return triple with { Predicate = new Iri(Example + "near") };
                yield return new Triple(triple.Object, new Iri(Example + "near"), triple.Subject, 1);
                break;
        }
    }

    private static Literal? Number(int? value) => value is null ? null : new Literal($"{value}", Vocabulary.XsdInteger);

    private static Literal? Date(string? value) => value is null ? null : new Literal(value, Vocabulary.XsdDate);

    private static Literal? Text(string? value) => value is null ? null : new Literal(value);

    private Group CreatePathGroup(int depth)
    {
        List<GroupElement> elements = [CreatePathPattern(depth)];
        List<MatchCondition> filters = [];

        // Groups are small: UNION within UNION soon makes a question that is too large for a database, such as Firebird with its
        // 256 tables. A path within a path has no alternative, for the same reason.
        int more = _random.Next(2);
        for (int count = 0; count < more; count++)
        {
            int kind = depth < 2 ? _random.Next(8) : 0;
            elements.Add(kind switch
            {
                < 2 => CreatePathPattern(depth),
                < 4 => CreatePattern(),
                < 6 => new Optional(CreatePathGroup(depth + 1)),
                6 => new Alternatives([CreatePathGroup(depth + 1), CreatePathGroup(depth + 1)]),
                _ => new Minus(CreatePathGroup(depth + 1)),
            });
        }

        if (depth == 0 && _random.Next(4) == 0)
        {
            // What is tested has only statements and paths, for the same reason.
            Group tested = CreatePathGroup(depth: 2);
            filters.Add(_random.Next(2) == 0 ? new NotExists(tested) : new Filter(new ExistsExpression(tested)));
        }

        return new Group(elements, filters);
    }

    // In inner groups the paths are shallower, for the same reason.
    private PathPattern CreatePathPattern(int group)
    {
        QuestionTerm subject = _random.Next(8) == 0 ? new Known(new Iri($"x:/{_random.Next(1, 7)}")) : CreateVariable();
        return new PathPattern(subject, CreatePath(depth: group == 0 ? 0 : 1 + _random.Next(2)), CreateObject());
    }

    private StandardPath CreatePath(int depth) => (depth < 2 ? _random.Next(depth == 0 ? 8 : 6) : 0) switch
    {
        < 3 => new StandardLink(Example + OneOf("owner", "owner", "owner", "owns", "near", "size", "size", "note", "label", "motto", "opened")),
        3 => new StandardInverse(CreatePath(depth + 1)),
        < 6 => new StandardSequence(CreatePath(depth + 1), CreatePath(depth + 1)),
        _ => new StandardAlternative(CreatePath(depth + 1), CreatePath(depth + 1)),
    };

    private static string WriteSparql(Group group) =>
        $"{{ {string.Join(" . ", group.Elements.Select(WriteSparql).Concat(group.Filters.Select(WriteSparql)))} }}";

    private static string WriteSparql(GroupElement element) => element switch
    {
        Pattern pattern => $"{WriteSparql(pattern.Subject)} <{pattern.Predicate}> {WriteSparql(pattern.Object)}",
        PathPattern path => $"{WriteSparql(path.Subject)} {WriteSparql(path.Path, tightness: 0)} {WriteSparql(path.Object)}",
        Optional optional => $"OPTIONAL {WriteSparql(optional.Group)}",
        Minus minus => $"MINUS {WriteSparql(minus.Group)}",
        Alternatives alternatives => string.Join(" UNION ", alternatives.Branches.Select(WriteSparql)),
        _ => throw new NotSupportedException(),
    };

    private static string WriteSparql(MatchCondition condition) => condition switch
    {
        NotExists absent => $"FILTER NOT EXISTS {WriteSparql(absent.Group)}",
        Filter { Expression: ExistsExpression exists } => $"FILTER EXISTS {WriteSparql(exists.Group)}",
        _ => throw new NotSupportedException(),
    };

    // Brackets only where the grammar needs them, so that ScOWL has to know which of /, ^ and | binds first.
    private static string WriteSparql(StandardPath path, int tightness)
    {
        (string text, int own) = path switch
        {
            StandardLink link => ($"<{link.Property}>", 3),
            StandardInverse inverse => ($"^{WriteSparql(inverse.Path, tightness: 3)}", 2),
            StandardSequence sequence => ($"{WriteSparql(sequence.First, tightness: 1)}/{WriteSparql(sequence.Second, tightness: 1)}", 1),
            StandardAlternative either => ($"{WriteSparql(either.Left, tightness: 0)}|{WriteSparql(either.Right, tightness: 0)}", 0),
            _ => throw new NotSupportedException(),
        };
        return own < tightness ? $"({text})" : text;
    }

    private static string WriteSparql(QuestionTerm term) => term switch
    {
        Variable variable => $"?{variable.Name}",
        Known { Term: Iri iri } => $"<{iri.Value}>",
        Known { Term: Literal { Language: string language } literal } => $"\"{literal.Text}\"@{language}",
        Known { Term: Literal literal } => $"\"{literal.Text}\"^^<{literal.Datatype}>",
        _ => throw new NotSupportedException(),
    };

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
        ExistsExpression exists => $"EXISTS {Write(exists.Group)}",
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

        if (_asksExists && depth < 3 && _random.Next(6) == 0)
        {
            filters.Add(new Filter(CreateTest(depth, [.. elements.SelectMany(element => element.Variables())])));
        }

        return new Group(elements, filters);
    }

    // EXISTS by itself, or with !, && and ||, beside another EXISTS or an ordinary condition.
    private Expression CreateTest(int depth, string[] near)
    {
        ExistsExpression exists = new(CreateGroup(depth + 1));
        return _random.Next(6) switch
        {
            0 or 1 => exists,
            2 => new NotExpression(exists),
            3 => new OrExpression([exists, CreateCondition(depth: 1, near)]),
            4 => new NotExpression(new AndExpression([exists, CreateCondition(depth: 1, near)])),
            _ => new OrExpression([new NotExpression(exists), new ExistsExpression(CreateGroup(depth + 1))]),
        };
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
        if (_random.Next(16) == 0)
        {
            return new Pattern(subject, Example + "opened", CreateObject());
        }

        return _random.Next(7) switch
        {
            6 => new Pattern(subject, Example + "size", CreateObject()),
            0 => new Pattern(subject, Vocabulary.RdfType, new Known(new Iri(Example + OneOf("Store", "Person", "Shop", "Keeper", "Holder")))),
            1 => new Pattern(subject, Example + "size", CreateObject()),
            2 => new Pattern(subject, Example + OneOf("note", "note", "label"), CreateObject()),
            3 => new Pattern(subject, Example + "motto", CreateObject()),
            _ => new Pattern(subject, Example + OneOf("owner", "owner", "owns", "near"), CreateObject()),
        };
    }

    private string OneOf(params string[] words) => words[_random.Next(words.Length)];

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
        2 => CreateWhole(),
        _ => new TermExpression(new Variable(near.FirstOrDefault(name => _random.Next(2) == 0) ?? CreateVariable(near).Name)),
    };

    private Expression CreateValue(int depth, string[] near)
    {
        int kind = _random.Next(depth < 2 ? 12 : 7);
        if (depth < 2 && _random.Next(5) == 0)
        {
            return CreateOtherFunction(depth + 1, near);
        }

        return depth < 2 && _random.Next(6) == 0 ? CreateArithmetic(depth, near) : kind switch
        {
            < 4 => new TermExpression(CreateVariable(near)),
            < 7 => new TermExpression(CreateKnown()),
            < 11 => new FunctionExpression(QuestionFunction.LowerCase + _random.Next(4), [CreateValue(depth + 1, near)]),
            _ => new FunctionExpression(QuestionFunction.Concatenate, [CreateValue(depth + 1, near), CreateValue(depth + 1, near)]),
        };
    }

    // Mostly with arguments of the right kind: with others the answer is an error, which matches nothing.
    private FunctionExpression CreateOtherFunction(int depth, string[] near)
    {
        if (_asksConversions && _random.Next(2) == 0)
        {
            return CreateConversion(depth, near);
        }

        QuestionFunction function = QuestionFunction.FirstValue + _random.Next(9);
        IReadOnlyList<Expression> arguments = function switch
        {
            QuestionFunction.FirstValue => [.. Enumerable.Range(0, _random.Next(1, 4)).Select(_ => _random.Next(2) == 0 ? CreateArithmetic(depth, near) : CreateValue(depth, near))],
            QuestionFunction.Choose => [CreateCondition(depth, near), CreateValue(depth, near), CreateValue(depth, near)],
            QuestionFunction.TextLength => [CreateText(depth, near)],
            QuestionFunction.Substring => [CreateText(depth, near), .. Enumerable.Range(0, _random.Next(1, 3)).Select(_ => _random.Next(4) == 0 ? CreateNumber(depth, near) : CreateWhole())],
            QuestionFunction.Absolute or QuestionFunction.Round => [CreateArithmetic(depth, near)],
            _ => [new TermExpression(_random.Next(6) == 0 ? CreateKnown() : CreateVariable(near))],
        };
        return new FunctionExpression(function, arguments);
    }

    // REPLACE, CEIL, FLOOR and the conversions, mostly with arguments that give them something to do.
    private FunctionExpression CreateConversion(int depth, string[] near)
    {
        QuestionFunction function = QuestionFunction.Replace + _random.Next(7);
        IReadOnlyList<Expression> arguments = function switch
        {
            QuestionFunction.Replace => [CreateText(depth, near), CreatePlainText("a", "b", "A", "", " "), CreatePlainText("", "a", "bb", " ")],
            QuestionFunction.ToText => [CreateValue(depth, near)],
            QuestionFunction.ToInteger or QuestionFunction.ToDecimal when _random.Next(3) == 0 =>
                [new FunctionExpression(QuestionFunction.Concatenate, [CreatePlainText("", " ", "-", "+", "1", "0."), _random.Next(2) == 0 ? CreatePlainText("2", "7 ", ".5", "x") : CreateText(depth, near)])],
            _ => [_random.Next(3) == 0 ? CreateValue(depth, near) : CreateArithmetic(depth, near)],
        };
        return new FunctionExpression(function, arguments);
    }

    private TermExpression CreatePlainText(params string[] texts) => new(new Known(new Literal(OneOf(texts))));

    private TermExpression CreateWhole() => new(new Known(new Literal($"{_random.Next(-1, 4)}", Vocabulary.XsdInteger)));

    private Expression CreateText(int depth, string[] near) => _random.Next(2) == 0
        ? CreateValue(depth, near)
        : new FunctionExpression(QuestionFunction.FirstValue, [new FunctionExpression(QuestionFunction.LowerCase, [CreateValue(depth, near)]), new TermExpression(new Known(new Literal("Abc")))]);

    private QuestionTerm CreateObject() => _random.Next(8) == 0 ? CreateKnown() : CreateVariable();

    private Variable CreateVariable() => new("abcde"[_random.Next(5)].ToString());

    // Mostly a variable that the expression can see. Now and then another one, which must be refused or have no value.
    private Variable CreateVariable(string[] near) =>
        near.Length == 0 || _random.Next(12) == 0 ? CreateVariable() : new Variable(near[_random.Next(near.Length)]);

    private Known CreateKnown() => new(_random.Next(13) switch
    {
        < 3 => new Literal($"{_random.Next(1, 3)}", Vocabulary.XsdInteger),
        < 6 => new Literal(new[] { "a", "b", "B", "Ab", string.Empty }[_random.Next(5)]),
        < 9 => new Literal("ab"[_random.Next(2)].ToString(), Vocabulary.RdfLangString, "en"),
        9 => new Literal(new[] { "2024-02-29", "2025-01-02" }[_random.Next(2)], Vocabulary.XsdDate),
        _ => new Iri($"x:/{_random.Next(1, 7)}"),
    });
}
