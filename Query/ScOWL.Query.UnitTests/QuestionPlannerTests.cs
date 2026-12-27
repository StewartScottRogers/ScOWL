using ScOWL.Databases.Abstractions;
using ScOWL.Mapping;
using ScOWL.Ontology;
using ScOWL.Rdf;

namespace ScOWL.Query;

[TestClass]
public sealed class QuestionPlannerTests
{
    private const string Meaning = "ex:Store rdfs:subClassOf ex:Party . ex:Person rdfs:subClassOf ex:Party . ex:size a owl:DatatypeProperty . ";

    private const string Tables = """
        ex:S rr:logicalTable [ rr:tableName "Store" ] ; rr:subjectMap [ rr:template "x:/party/{SID}" ; rr:class ex:Store ] ;
            rr:predicateObjectMap [ rr:predicate ex:size ; rr:objectMap [ rr:column "Size" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate ex:motto ; rr:objectMap [ rr:column "Motto" ; rr:language "en" ] ] ,
                [ rr:predicate ex:note ; rr:objectMap [ rr:column "Note" ] ] ,
                [ rr:predicate ex:owner ; rr:objectMap [ rr:parentTriplesMap ex:P ; rr:joinCondition [ rr:child "Owner" ; rr:parent "Code" ] ] ] ,
                [ rr:predicate ex:self ; rr:objectMap [ rr:parentTriplesMap ex:S ] ] .
        ex:P rr:logicalTable [ rr:tableName "Person" ] ; rr:subjectMap [ rr:template "x:/party/{PID}" ; rr:class ex:Person ] ;
            rr:predicateObjectMap [ rr:predicate ex:note ; rr:objectMap [ rr:column "Note" ; rr:datatype xsd:date ] ] .
        ex:L rr:logicalTable [ rr:tableName "Line" ] ; rr:subjectMap [ rr:template "x:/line/{A}/{B}" ; rr:class ex:Line ] .
        """;

    private readonly QuestionPlanner _planner = CreatePlanner();

    [TestMethod]
    public void Plan_MoreGeneralClass_AsksBothTablesForOneSlot()
    {
        QuestionPlan plan = Plan("SELECT ?p { ?p a ex:Party }");

        CollectionAssert.AreEquivalent(new[] { "Person", "Store" }, plan.Query!.Blocks.Select(block => block.Tables.Single().Table.Name).ToArray());
        Assert.HasCount(1, plan.Query.Projection);
    }

    [TestMethod]
    public void Plan_Join_ComparesTheLinkedColumns()
    {
        SelectBlock block = Plan("SELECT ?s { ?s ex:owner ?o }").Query!.Blocks.Single();

        Assert.HasCount(2, block.Tables);
        Assert.Contains(
            new Comparison(new ColumnOperand(new("t0", "Owner")), ComparisonOperator.Equal, new ColumnOperand(new("t1", "Code"))),
            block.Conditions);
    }

    [TestMethod]
    public void Plan_LinkWithoutAJoin_StaysInTheRow()
    {
        Assert.HasCount(1, Plan("SELECT ?o { ?s ex:self ?o }").Query!.Blocks.Single().Tables);
    }

    [TestMethod]
    public void Plan_KnownIri_BecomesItsColumnValues()
    {
        Condition[] conditions = Plan("SELECT ?n { <x:/party/7> ex:size ?n }").Query!.Blocks.Single().Conditions.ToArray();

        Assert.Contains(new Comparison(new ColumnOperand(new("t0", "SID")), ComparisonOperator.Equal, new ValueOperand("7")), conditions);
    }

    [TestMethod]
    [DataRow("SELECT ?n { <x:/other/7> ex:size ?n }")]
    [DataRow("SELECT ?s { ?s ex:size \"big\" }")]
    [DataRow("SELECT ?s { ?s ex:motto \"Hi\"@de }")]
    [DataRow("SELECT ?s { ?s ex:size <x:/party/7> }")]
    [DataRow("SELECT ?s { ?s a ex:Store ; a ex:Line }")]
    [DataRow("SELECT ?s { ?s ex:size ?n FILTER(?s < 5) }")]
    public void Plan_ImpossibleQuestion_NeedsNoDatabase(string query)
    {
        QuestionPlan plan = Plan(query);

        Assert.IsNull(plan.Query);
        Assert.IsEmpty(QuestionAnswerer.Answer(plan, new FakeSession(), CancellationToken.None));
    }

    [TestMethod]
    [DataRow("FILTER(?n > 5)", ComparisonOperator.Greater, 5L)]
    [DataRow("FILTER(5 > ?n)", ComparisonOperator.Less, 5L)]
    [DataRow("FILTER(5 <= ?n)", ComparisonOperator.GreaterOrEqual, 5L)]
    [DataRow("FILTER(?n = 1.5e0)", ComparisonOperator.Equal, 1.5)]
    public void Plan_Filter_ComparesTheColumn(string filter, ComparisonOperator comparison, object value)
    {
        SelectBlock block = Plan($"SELECT ?n {{ ?s ex:size ?n {filter} }}").Query!.Blocks.Single();

        Assert.AreEqual(new Comparison(new ColumnOperand(new("t0", "Size")), comparison, new ValueOperand(value)), block.Conditions[^1]);
    }

    [TestMethod]
    public void Plan_FilterThatAnIriIsNotAnother_KeepsOtherThings()
    {
        Assert.AreEqual(
            new Comparison(new ColumnOperand(new("t0", "SID")), ComparisonOperator.NotEqual, new ValueOperand("7")),
            Plan("SELECT ?s { ?s a ex:Store FILTER(?s != <x:/party/7>) }").Query!.Blocks.Single().Conditions[^1]);
        Assert.IsNotNull(Plan("SELECT ?s { ?s a ex:Store FILTER(?s != <x:/else/7>) }").Query);
        Assert.IsNotNull(Plan("SELECT ?s { ?s ex:size ?n FILTER(?s != ?n) }").Query);
    }

    [TestMethod]
    public void Answer_ValuesOfTwoShapes_KeepTheirOwnDatatypes()
    {
        QuestionPlan plan = Plan("SELECT ?note { ?s ex:note ?note }");
        FakeSession session = new([null, "free"], [new DateOnly(2025, 1, 2), null]);

        RdfTerm[] notes = QuestionAnswerer.Answer(plan, session, CancellationToken.None).Select(answer => answer[0]).ToArray();

        CollectionAssert.AreEqual(new RdfTerm[] { new Literal("free"), new Literal("2025-01-02", Vocabulary.XsdDate) }, notes);
        Assert.HasCount(2, plan.Query!.Blocks);
        Assert.IsTrue(plan.Query.Blocks.All(block => block.Slots.OfType<EmptySlot>().Count() == 1));
    }

    [TestMethod]
    public void Answer_EveryDatabaseValue_IsWrittenAsRdfWritesIt()
    {
        (object Value, Literal Expected)[] cases =
        [
            (5L, new Literal("5", Vocabulary.XsdInteger)),
            (900.0000m, new Literal("900", Vocabulary.XsdDecimal)),
            (0.1, new Literal("0.1", Vocabulary.XsdDouble)),
            (double.PositiveInfinity, new Literal("INF", Vocabulary.XsdDouble)),
            (double.NegativeInfinity, new Literal("-INF", Vocabulary.XsdDouble)),
            (true, new Literal("true", Vocabulary.XsdBoolean)),
            (new DateTime(2025, 1, 2, 3, 4, 5), new Literal("2025-01-02T03:04:05", Vocabulary.XsdDateTime)),
            (new byte[] { 1, 255 }, new Literal("01FF", Vocabulary.XsdHexBinary)),
        ];

        foreach ((object value, Literal expected) in cases)
        {
            Assert.AreEqual(expected, new LiteralShape(null, null).CreateTerm([value]));
        }

        Assert.AreEqual(new Literal("Hi", Vocabulary.RdfLangString, "en"), new LiteralShape(null, "en").CreateTerm(["Hi"]));
    }

    [TestMethod]
    public void Plan_OrderDistinctAndPaging_AreCarriedOver()
    {
        RelationalQuery query = Plan("SELECT DISTINCT ?n { ?s ex:size ?n } ORDER BY DESC(?n) LIMIT 3 OFFSET 2").Query!;

        Assert.IsTrue(query.IsDistinct);
        Assert.AreEqual((2L, 3L), (query.Offset, query.Limit));
        Assert.AreEqual(new SlotOrder(query.Projection.Single(), true), query.Order.Single());
    }

    [TestMethod]
    [DataRow("SELECT ?x { ?s ex:size ?n }", "No statement in the question mentions ?x")]
    [DataRow("SELECT ?n { ?s ex:size ?n FILTER(?x > 1) }", "No statement in the question mentions ?x")]
    [DataRow("SELECT ?n { ?s ex:weight ?n }", "link no table to weight")]
    [DataRow("SELECT ?t { ?s a ?t }", "asking for the class")]
    [DataRow("SELECT ?n { ?s ex:size ?n FILTER(1 = 1) }", "at least one variable")]
    [DataRow("SELECT DISTINCT ?n { ?s ex:size ?n } ORDER BY ?s", "With DISTINCT, ?s")]
    [DataRow("SELECT * { <x:/party/1> ex:size 5 }", "with a variable in it")]
    [DataRow("SELECT ?l { ?l a ex:Line FILTER(?l != <x:/line/1/2>) }", "does not support != ")]
    [DataRow("SELECT ?a { ?a a ex:Store . ?b a ex:Store FILTER(?a != ?b) }", "cannot compare")]
    [DataRow("SELECT ?s { ?s ex:size \"five\"^^xsd:integer }", "not a number")]
    [DataRow("SELECT ?a { ?a a ex:Party . ?b a ex:Party . ?c a ex:Party . ?d a ex:Party . ?e a ex:Party . ?f a ex:Party . ?g a ex:Party . ?h a ex:Party . ?i a ex:Party }", "more than 500 ways")]
    public void Plan_UnusableQuestion_SaysWhy(string query, string expected)
    {
        Assert.Contains(expected, Assert.ThrowsExactly<QuestionException>(() => Plan(query)).Message);
    }

    [TestMethod]
    public void Plan_ManyQuestionsAtOnce_DoNotDisturbEachOther()
    {
        bool[] isRight = new bool[200];

        Parallel.For(0, isRight.Length, index =>
            isRight[index] = Plan($"SELECT ?n {{ <x:/party/{index}> ex:size ?n }}").Query!.Blocks.Single().Conditions
                .Contains(new Comparison(new ColumnOperand(new("t0", "SID")), ComparisonOperator.Equal, new ValueOperand($"{index}"))));

        Assert.IsTrue(isRight.All(right => right));
    }

    private static QuestionPlanner CreatePlanner()
    {
        OntologyGraph graph = OntologyText.Merge(Meaning, Tables);
        return new QuestionPlanner(OntologyModel.Build(graph), R2rmlReader.Read(graph));
    }

    private QuestionPlan Plan(string query) =>
        _planner.Plan(SparqlParser.Parse("PREFIX ex: <http://example.com/> PREFIX xsd: <http://www.w3.org/2001/XMLSchema#> " + query));

    private sealed class FakeSession(params object?[][] rows) : IDatabaseSession
    {
        public IReadOnlyList<DatabaseColumn> ReadColumns() => [];

        public IEnumerable<IReadOnlyList<object?>> Run(RelationalQuery query, CancellationToken cancellationToken) => rows;

        public void Dispose()
        {
        }
    }
}
