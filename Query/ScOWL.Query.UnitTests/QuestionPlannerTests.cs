using ScOWL.Databases.Abstractions;
using ScOWL.Mapping;
using ScOWL.Ontology;
using ScOWL.Rdf;

namespace ScOWL.Query;

[TestClass]
public sealed class QuestionPlannerTests
{
    private const string Meaning = "ex:Store rdfs:subClassOf ex:Party . ex:Person rdfs:subClassOf ex:Party . ex:size a owl:DatatypeProperty . ex:rate a owl:DatatypeProperty ; rdfs:range xsd:float . ";

    private const string Tables = """
        ex:S rr:logicalTable [ rr:tableName "Store" ] ; rr:subjectMap [ rr:template "x:/party/{SID}" ; rr:class ex:Store ] ;
            rr:predicateObjectMap [ rr:predicate ex:size ; rr:objectMap [ rr:column "Size" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate ex:motto ; rr:objectMap [ rr:column "Motto" ; rr:language "en" ] ] ,
                [ rr:predicate ex:note ; rr:objectMap [ rr:column "Note" ] ] ,
                [ rr:predicate ex:rate ; rr:objectMap [ rr:column "Rate" ] ] ,
                [ rr:predicate ex:opened ; rr:objectMap [ rr:column "Opened" ; rr:datatype xsd:dateTime ] ] ,
                [ rr:predicate ex:owner ; rr:objectMap [ rr:parentTriplesMap ex:P ; rr:joinCondition [ rr:child "Owner" ; rr:parent "Code" ] ] ] ,
                [ rr:predicate ex:self ; rr:objectMap [ rr:parentTriplesMap ex:S ] ] .
        ex:P rr:logicalTable [ rr:tableName "Person" ] ; rr:subjectMap [ rr:template "x:/party/{PID}" ; rr:class ex:Person ] ;
            rr:predicateObjectMap [ rr:predicate ex:note ; rr:objectMap [ rr:column "Note" ; rr:datatype xsd:date ] ] .
        ex:K rr:logicalTable [ rr:tableName "Kiosk" ] ; rr:subjectMap [ rr:template "x:/kiosk/{KID}" ; rr:class ex:Kiosk ] ;
            rr:predicateObjectMap [ rr:predicate ex:kind ; rr:object "small"@en , 5 , ex:Retail ] , [ rr:predicate ex:ware ; rr:objectMap [ rr:column "Ware" ; rr:datatype xsd:string ] , [ rr:constant "tea" ] ] .
        ex:C rr:logicalTable [ rr:tableName "Setting" ] ; rr:subject <x:/company> ;
            rr:predicateObjectMap [ rr:predicateMap [ rr:constant ex:slogan ] ; rr:objectMap [ rr:column "Slogan" ; rr:language "en" ] ] .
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
    public void Plan_SelectInsideAQuestion_IsATableOfItsOwn()
    {
        QuestionPlan plan = Plan("SELECT ?s ?n { { SELECT ?s (COUNT(*) AS ?n) { ?s ex:size ?x } GROUP BY ?s } ?s ex:motto ?m }");

        SelectBlock block = plan.Query!.Blocks.Single();
        RelationalQuery inner = block.Tables[0].Query!;
        Assert.AreEqual("Store", inner.Blocks.Single().Tables.Single().Table.Name);
        Assert.AreEqual("Store", block.Tables[1].Table.Name);
        Assert.IsNotNull(inner.Grouping);
    }

    [TestMethod]
    public void Plan_InnerSelectsThatMultiply_AreRefusedInsteadOfFillingTheMemory()
    {
        // A party is in two tables, so each level writes the one inside it twice.
        string query = "?p a ex:Party";
        for (int level = 0; level < 20; level++)
        {
            query = $"?p a ex:Party {{ SELECT DISTINCT ?p {{ {query} }} }}";
        }

        QuestionException exception = Assert.ThrowsExactly<QuestionException>(() => Plan($"SELECT ?p {{ {query} }}"));

        Assert.Contains("more than 500 ways", exception.Message);
    }

    [TestMethod]
    [DataRow("SELECT ?x { { SELECT ?x { ?i ex:size ?x } ORDER BY ?x } }", "ORDER BY in an inner SELECT")]
    [DataRow("SELECT ?x { { SELECT ?x { ?i ex:size ?x } LIMIT 1 } }", "LIMIT in an inner SELECT")]
    [DataRow("SELECT ?x { { SELECT ?x { ?i ex:size ?x } OFFSET 1 } }", "OFFSET in an inner SELECT")]
    [DataRow("SELECT ?x { { SELECT ?x { ?i ex:size ?x } VALUES ?x { 1 } } }", "VALUES in an inner SELECT")]
    [DataRow("SELECT ?x { ?i ex:size ?y OPTIONAL { SELECT ?i ?x { ?i ex:size ?x } } }", "inside OPTIONAL")]
    [DataRow("SELECT ?i { ?i ex:size ?y MINUS { SELECT ?i { ?i ex:size ?x } } }", "inside MINUS")]
    [DataRow("SELECT ?i { { SELECT DISTINCT ?i { ?i ex:size ?x } } UNION { ?i ex:motto ?m } }", "inside UNION")]
    [DataRow("SELECT ?i { ?i ex:size ?y FILTER EXISTS { SELECT ?i { ?i ex:size ?x } } }", "inside EXISTS")]
    [DataRow("SELECT ?i { ?i ex:size ?y FILTER NOT EXISTS { { SELECT ?i { ?i ex:size ?x } } } }", "inside NOT EXISTS")]
    [DataRow("SELECT ?x { { SELECT ?x { ?i ex:size ?x } } }", "same row twice")]
    [DataRow("SELECT ?n { { SELECT (COUNT(*) AS ?n) { ?i ex:size ?x } GROUP BY ?x } }", "every variable that it groups by")]
    [DataRow("SELECT ?x { { SELECT DISTINCT ?i ?x { ?i ex:size ?y OPTIONAL { ?i ex:motto ?x } } } }", "?x without a value")]
    [DataRow("SELECT ?m { { SELECT (MAX(?x) AS ?m) { ?i ex:size ?x } } }", "MIN or MAX without GROUP BY")]
    [DataRow("SELECT ?t { { SELECT ?i (xsd:string(?n) AS ?t) { { SELECT ?i (SUM(?x) AS ?n) { ?i ex:rate ?x } GROUP BY ?i } } } }", "what an inner SELECT calculates")]
    public void Plan_InnerSelectThatScOWLCannotAnswerRightly_IsRefusedByName(string query, string expected)
    {
        QuestionException exception = Assert.ThrowsExactly<QuestionException>(() => Plan(query));

        Assert.Contains(expected, exception.Message);
    }

    [TestMethod]
    [DataRow("ex:Q owl:equivalentClass ex:Person .", "SELECT ?i { ?i a ex:Q }", "Person")]
    [DataRow("ex:Person owl:equivalentClass ex:Q .", "SELECT ?i { ?i a ex:Q }", "Person")]
    [DataRow("ex:Q owl:equivalentClass ex:R . ex:R owl:equivalentClass ex:Person . ex:Person owl:equivalentClass ex:Q .", "SELECT ?i { ?i a ex:Q }", "Person")]
    [DataRow("ex:q owl:equivalentProperty ex:size .", "SELECT ?x { ?i ex:q ?x }", "Store")]
    [DataRow("ex:size owl:equivalentProperty ex:q .", "SELECT ?x { ?i ex:q ?x }", "Store")]
    [DataRow("ex:size rdfs:domain ex:Q .", "SELECT ?i { ?i a ex:Q }", "Store")]
    [DataRow("ex:slogan rdfs:domain ex:Q .", "SELECT ?i { ?i a ex:Q }", "Setting")]
    public void Plan_WordThatOnlyTheOntologyKnows_AsksTheTable(string meaning, string query, string table)
    {
        QuestionPlan plan = Plan(query, CreatePlanner(meaning + Tables));

        Assert.AreEqual(table, plan.Query!.Blocks.Single().Tables.Single().Table.Name);
    }

    [TestMethod]
    [DataRow("ex:owner rdfs:domain ex:Q .")]
    [DataRow("ex:owner rdfs:range ex:Q .")]
    [DataRow("ex:owner rdfs:subPropertyOf ex:linked . ex:linked rdfs:range ex:R . ex:R rdfs:subClassOf ex:Q .")]
    [DataRow("ex:q owl:inverseOf ex:owner . ex:q rdfs:domain ex:Q .")]
    [DataRow("ex:owner owl:inverseOf ex:q . ex:q rdfs:range ex:Q .")]
    public void Plan_DomainOrRangeOfALink_FindsThingsInTheLinkedTables(string meaning)
    {
        SelectBlock block = Plan("SELECT ?i { ?i a ex:Q }", CreatePlanner(meaning + Tables)).Query!.Blocks.Single();

        // Only a row of a store that has an owner makes either of the two a Q.
        CollectionAssert.AreEqual(new[] { "Store", "Person" }, block.Tables.Select(use => use.Table.Name).ToArray());
    }

    [TestMethod]
    [DataRow("ex:q owl:inverseOf ex:owner .")]
    [DataRow("ex:owner owl:inverseOf ex:q .")]
    [DataRow("ex:r owl:inverseOf ex:owner . ex:q owl:equivalentProperty ex:r .")]
    [DataRow("ex:r rdfs:subPropertyOf ex:q . ex:r owl:inverseOf ex:owner .")]
    public void Plan_InverseProperty_ReadsTheLinkBackwards(string meaning)
    {
        QuestionPlanner planner = CreatePlanner(meaning + Tables);

        QuestionPlan inverse = Plan("SELECT ?i ?x { ?i ex:q ?x }", planner);
        QuestionPlan direct = Plan("SELECT ?i ?x { ?x ex:owner ?i }", planner);

        CollectionAssert.AreEqual(
            direct.Variables.Select(answer => answer.Sources.Single().Shape).ToArray(),
            inverse.Variables.Select(answer => answer.Sources.Single().Shape).ToArray());
    }

    [TestMethod]
    public void Plan_InverseOfAnInverse_ReadsTheLinkForwards()
    {
        QuestionPlanner planner = CreatePlanner("ex:r owl:inverseOf ex:owner . ex:q owl:inverseOf ex:r ." + Tables);

        Assert.AreEqual(
            Plan("SELECT ?x { ?i ex:owner ?x }", planner).Variables.Single().Sources.Single().Shape,
            Plan("SELECT ?x { ?i ex:q ?x }", planner).Variables.Single().Sources.Single().Shape);
    }

    [TestMethod]
    [DataRow("ex:q owl:inverseOf ex:size .", "SELECT ?i { ?i ex:q ?x }")]
    [DataRow("ex:size rdfs:range ex:Q .", "SELECT ?i { ?i a ex:Q }")]
    [DataRow("ex:Q owl:equivalentClass owl:Thing . ex:R owl:equivalentClass owl:Thing . ex:Person rdfs:subClassOf ex:R .", "SELECT ?i { ?i a ex:Q }")]
    public void Plan_StatementThatNoTableCanMake_IsRefused(string meaning, string query) =>
        Assert.Contains("link no table to", Assert.ThrowsExactly<QuestionException>(() => Plan(query, CreatePlanner(meaning + Tables))).Message);

    [TestMethod]
    public void Plan_DomainOfAClassThatTheTableHasAlready_AddsNoTable()
    {
        QuestionPlan plan = Plan("SELECT ?i { ?i a ex:Person }", CreatePlanner("ex:note rdfs:domain ex:Person . ex:owner rdfs:range ex:Person ." + Tables));

        // The note of a store makes the store a person too. The owner of a store is joined to a person, who answers already.
        CollectionAssert.AreEquivalent(new[] { "Person", "Store" }, plan.Query!.Blocks.Select(block => block.Tables.Single().Table.Name).ToArray());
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

        Assert.Contains(new Comparison(new ColumnOperand(new("t0", "SID")), ComparisonOperator.Equal, new ValueOperand("7"), AreKeys: true), conditions);
    }

    [TestMethod]
    [DataRow("opened", "xsd:dateTime", true)]
    [DataRow("note", "xsd:dateTime", true)]
    [DataRow("note", "xsd:string", false)]
    public void Plan_ComparisonWithADateTime_SaysThatBothAreMoments(string property, string datatype, bool areMoments)
    {
        RelationalQuery query = Plan($"SELECT ?s {{ ?s a ex:Store ; ex:{property} ?at FILTER(?at < \"2026-02-01T00:00:00\"^^{datatype}) }}").Query!;

        Assert.AreEqual(areMoments, query.Blocks.Single().Conditions.OfType<Comparison>().Single(comparison => comparison.Right is ValueOperand).AreMoments);
    }

    [TestMethod]
    public void Plan_HavingWithADateTime_SaysThatBothAreMoments()
    {
        RelationalQuery query = Plan("SELECT ?s (MAX(?at) AS ?last) { ?s ex:opened ?at } GROUP BY ?s HAVING(MAX(?at) >= \"2026-02-01T00:00:00\"^^xsd:dateTime)").Query!;

        Assert.IsTrue(query.GroupConditions.Single().AreMoments);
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
            new Comparison(new ColumnOperand(new("t0", "SID")), ComparisonOperator.NotEqual, new ValueOperand("7"), AreKeys: true),
            Plan("SELECT ?s { ?s a ex:Store FILTER(?s != <x:/party/7>) }").Query!.Blocks.Single().Conditions[^1]);
        Assert.IsNotNull(Plan("SELECT ?s { ?s a ex:Store FILTER(?s != <x:/else/7>) }").Query);
        Assert.IsNotNull(Plan("SELECT ?s { ?s ex:size ?n FILTER(?s != ?n) }").Query);
    }

    [TestMethod]
    public void Plan_ThingThatIsNotAnother_DiffersInAtLeastOnePart()
    {
        Condition[] conditions = [.. Plan("SELECT ?l { ?l a ex:Line FILTER(?l != <x:/line/1/2>) }").Query!.Blocks.Single().Conditions];

        AnyOf different = conditions.OfType<AnyOf>().Single();
        Assert.Contains(new Comparison(new ColumnOperand(new("t0", "A")), ComparisonOperator.NotEqual, new ValueOperand("1"), AreKeys: true), different.Conditions);
        Assert.Contains(new Comparison(new ColumnOperand(new("t0", "B")), ComparisonOperator.NotEqual, new ValueOperand("2"), AreKeys: true), different.Conditions);
    }

    // Comparing a number with a text is an error in SPARQL. "Not an error" is an error too, but "true or an error" is true.
    [TestMethod]
    [DataRow("?n = \"x\"", false)]
    [DataRow("!(?n = \"x\")", false)]
    [DataRow("?n = \"x\" || ?n > 1", true)]
    [DataRow("!(?n = \"x\" || ?n > 1)", false)]
    [DataRow("!(?n = \"x\" && ?n > 1)", true)]
    [DataRow("1 = 1.0", true)]
    [DataRow("LCASE(\"AB\") = \"ab\"", true)]
    [DataRow("CONTAINS(\"abc\", \"B\")", false)]
    [DataRow("CONTAINS(?m, \"a\"@en)", true)]
    [DataRow("CONTAINS(?m, \"a\"@de)", false)]
    [DataRow("LANG(?m) = \"en\"", true)]
    [DataRow("LANG(?n) = \"\"", true)]
    [DataRow("LCASE(?n) = \"5\"", false)]
    [DataRow("?n IN ()", false)]
    [DataRow("1 / 0 = 1", false)]
    [DataRow("!(?n / 0 = 1)", false)]
    [DataRow("?m + 1 = 1", false)]
    [DataRow("7 / 2 = 3.5", true)]
    [DataRow("2 - 3 * -1 = 5", true)]
    [DataRow("1.5e0 * 2 = 3", true)]
    [DataRow("COALESCE(1 / 0, ?m + 1, 5) = 5", true)]
    [DataRow("COALESCE() = 5", false)]
    [DataRow("IF(?n = \"x\", 1, 1) = 1", false)]
    [DataRow("IF(1 > 2, ?m + 1, 5) = 5", true)]
    [DataRow("IF(1 > 2, ?n > 1, 1 = 1)", true)]
    [DataRow("COALESCE(?n = \"x\", 1 = 2)", false)]
    [DataRow("COALESCE(?n = \"x\", 1 = 1)", true)]
    [DataRow("STRLEN(\"a😀\") = 2", true)]
    [DataRow("STRLEN(?n) = 1", false)]
    [DataRow("SUBSTR(\"a😀bc\", 2, 2) = \"😀b\"", true)]
    [DataRow("SUBSTR(\"abc\", 0, 2) = \"a\"", true)]
    [DataRow("SUBSTR(\"abc\", 1.0) = \"abc\"", false)]
    [DataRow("LANG(SUBSTR(?m, 1, ?n)) = \"en\"", true)]
    [DataRow("ROUND(-2.5) = -2 && ROUND(2.5) = 3 && ROUND(-0.2e0) = 0", true)]
    [DataRow("ABS(-2) = 2 && ABS(-0.5e0) = 0.5", true)]
    [DataRow("ABS(?m) = 2", false)]
    [DataRow("YEAR(\"2025-01-02T03:04:05Z\"^^xsd:dateTime) + MONTH(\"2025-01-02\"^^xsd:date) = 2026", true)]
    [DataRow("DAY(\"2025-02-30\"^^xsd:date) = 30", false)]
    [DataRow("YEAR(?n) = 5", false)]
    [DataRow("FLOOR(-2.5) = -3 && CEIL(-2.5) = -2 && FLOOR(2.5e0) = 2 && CEIL(2) = 2", true)]
    [DataRow("FLOOR(?m) = 1", false)]
    [DataRow("xsd:decimal(\"0.00000000000000000000000000001\") = 0", false)]
    [DataRow("xsd:decimal(0.00000000000000000000000000001) = 0", false)]
    [DataRow("xsd:double(0.00000000000000000000000000001) = 0", false)]
    [DataRow("xsd:decimal(\"0.0000000000000000000000000001\") > 0 && xsd:decimal(\"1.50000000000000000000000000000000\") = 1.5", true)]
    [DataRow("xsd:integer(\" -07 \") = -7 && xsd:integer(-2.9) = -2 && xsd:integer(2.9e0) = 2", true)]
    [DataRow("xsd:integer(true) = 1 && xsd:decimal(\"+.5\") = 0.5 && xsd:double(\"1e2\") = 100", true)]
    [DataRow("xsd:integer(\"1.5\") = 1", false)]
    [DataRow("!(xsd:integer(\"x\") = 0)", false)]
    [DataRow("xsd:integer(\"99999999999999999999\") > 0", false)]
    [DataRow("xsd:decimal(\"1.0000000000000000000000000000001\") > 0", false)]
    [DataRow("xsd:decimal(\"1e2\") = 100", false)]
    [DataRow("xsd:integer(\"2025-01-02\"^^xsd:date) = 2025", false)]
    [DataRow("xsd:integer(?m) = 1", false)]
    [DataRow("xsd:string(true) = \"true\" && xsd:string(<x:/a>) = \"x:/a\"", true)]
    [DataRow("REPLACE(\"abcABC\", \"b\", \"\") = \"acABC\" && REPLACE(\"aaa\", \"aa\", \"b\") = \"ba\"", true)]
    [DataRow("REPLACE(\"abc\", \"\", \"x\") = \"abc\"", false)]
    public void Plan_Condition_IsDecidedBeforeTheDatabaseWherePossible(string condition, bool canHold)
    {
        QuestionPlan plan = Plan($"SELECT ?s {{ ?s ex:size ?n ; ex:motto ?m FILTER({condition}) }}");

        Assert.AreEqual(canHold, plan.Query is not null);
    }

    [TestMethod]
    [DataRow("FLOOR(?w)", "ontology files call numbers")]
    [DataRow("xsd:integer(?w)", "a value whose datatype the ontology files do not say")]
    [DataRow("xsd:decimal(?r)", "an xsd:double or xsd:float from the database")]
    [DataRow("xsd:double(?k2)", "a text from the database")]
    [DataRow("xsd:string(?n)", "a number")]
    [DataRow("xsd:string(?s)", "a thing")]
    [DataRow("xsd:integer(\"1\"^^<x:type>)", "a value of the datatype <x:type>")]
    [DataRow("xsd:double(\"INF\")", "INF, NaN")]
    [DataRow("CEIL(0.00000000000000000000000000001)", "more digits than it keeps")]
    [DataRow("SUBSTR(?k2, xsd:integer(SUBSTR(?k2, xsd:integer(SUBSTR(?k2, xsd:integer(SUBSTR(?k2, xsd:integer(SUBSTR(?k2, xsd:integer(SUBSTR(?k2, xsd:integer(SUBSTR(?k2, xsd:integer(SUBSTR(?k2, xsd:integer(SUBSTR(?k2, xsd:integer(?k2))))))))))))))))))", "too large")]
    public void Plan_ConversionThatScOWLCannotBeSureOf_IsRefused(string value, string expected)
    {
        QuestionException exception = Assert.ThrowsExactly<QuestionException>(() =>
            Plan($"SELECT ({value} AS ?v) {{ ?s ex:size ?n ; ex:rate ?r ; ex:note ?w . ?k a ex:Kiosk ; ex:ware ?k2 . }}"));

        Assert.Contains(expected, exception.Message);
    }

    [TestMethod]
    public void Plan_ColumnWithoutADatatype_IsCalculatedWithByThePropertysRange()
    {
        QuestionPlan plan = Plan("SELECT ?r ?d { ?s ex:rate ?r BIND(?r + 1 AS ?d) }");

        Slot[] slots = [.. plan.Query!.Blocks.Single().Slots];
        Assert.AreEqual(NumberKind.Real, slots.OfType<NumberSlot>().Single().Number.Kind);
        Assert.AreEqual(new LiteralShape(null, null), plan.Variables[0].Sources.Single().Shape);
    }

    // The numbers 1 and 1.0 are equal, so FILTER finds them. But they are two terms, so one variable cannot be both.
    [TestMethod]
    [DataRow("BIND(1.0 AS ?n) ?s ex:size ?n", false)]
    [DataRow("BIND(1 AS ?n) ?s ex:size ?n", true)]
    [DataRow("BIND(1.0 AS ?m) ?s ex:size ?n FILTER(?n = ?m)", true)]
    public void Plan_VariableUsedAgain_MustBeTheSameTermAndNotOnlyEqual(string rest, bool canMatch)
    {
        Assert.AreEqual(canMatch, Plan($"SELECT ?s {{ ?p a ex:Person . {rest} }}").Query is not null);
    }

    [TestMethod]
    public void Plan_ThingComparedWithADivision_NeedsTheDivisionToHaveAValue()
    {
        Condition[] conditions = [.. Plan("SELECT ?s { ?s ex:size ?n FILTER(?s != 1 / ?n) }").Query!.Blocks.Single().Conditions];

        Assert.Contains(new Comparison(new ColumnOperand(new("t0", "Size")), ComparisonOperator.NotEqual, new ValueOperand(0L)), conditions);
    }

    [TestMethod]
    public void Plan_Division_SplitsTheRowsByTheDivisorOnce()
    {
        SelectBlock[] blocks = [.. Plan("SELECT * { ?s ex:size ?n BIND(1 / ?n AS ?a) BIND(?a * ?a AS ?b) }").Query!.Blocks];

        Comparison isThere = new(new ColumnOperand(new("t0", "Size")), ComparisonOperator.NotEqual, new ValueOperand(0L));
        Assert.HasCount(2, blocks);
        Assert.Contains(isThere, blocks[0].Conditions);
        Assert.Contains(isThere with { Operator = ComparisonOperator.Equal }, blocks[1].Conditions);
    }

    [TestMethod]
    [DataRow("IF(?n > 1, ?n, 0)", 2)]
    [DataRow("COALESCE(1 / ?n, 0.0)", 2)]
    [DataRow("COALESCE(?n, 1 / 0)", 1)]
    [DataRow("IF(1 / ?n > 1, 1, 2)", 3)]
    [DataRow("IF(?n > 1, IF(?n > 1, 1, 2), 3)", 2)]
    public void Plan_ValueThatDependsOnTheRow_MakesABlockForEachCaseThatCanBe(string value, int blocks)
    {
        Assert.HasCount(blocks, Plan($"SELECT * {{ ?s ex:size ?n BIND({value} AS ?v) }}").Query!.Blocks);
    }

    [TestMethod]
    [DataRow("?s ex:size ?n BIND(IF(?n > 1, ?n, 0) AS ?v)")]
    [DataRow("?s ex:motto ?m OPTIONAL { ?s ex:size ?n } BIND(COALESCE(?n, 0) AS ?v)")]
    public void Plan_TotalOfNumbersAndAFixedOne_UsesOneSlot(string where)
    {
        RelationalQuery query = Plan($"SELECT (SUM(?v) AS ?t) {{ {where} }}").Query!;

        int slot = ((AggregateOutput)query.Projection.Single()).Slot;
        CollectionAssert.AreEquivalent(new[] { typeof(ColumnSlot), typeof(NumberSlot) }, query.Blocks.Select(block => block.Slots[slot].GetType()).ToArray());
    }

    [TestMethod]
    [DataRow("xsd:decimal", NumberKind.Exact)]
    [DataRow("xsd:double", NumberKind.Real)]
    [DataRow("xsd:float", NumberKind.Real)]
    [DataRow("xsd:int", NumberKind.Whole)]
    [DataRow("xsd:long", NumberKind.Whole)]
    public void Plan_TotalWithAFixedZero_GivesTheZeroTheDatatypeOfTheOthers(string datatype, NumberKind kind)
    {
        QuestionPlanner planner = CreatePlanner(Tables.Replace("rr:datatype xsd:integer", $"rr:datatype {datatype}", StringComparison.Ordinal));

        RelationalQuery query = Plan("SELECT (SUM(COALESCE(?n, 0)) AS ?t) (AVG(COALESCE(?n, 0)) AS ?a) { ?s ex:motto ?m OPTIONAL { ?s ex:size ?n } }", planner).Query!;

        foreach (AggregateOutput output in query.Projection.Cast<AggregateOutput>())
        {
            NumberSlot zero = query.Blocks.Select(block => block.Slots[output.Slot]).OfType<NumberSlot>().Single();
            Assert.AreEqual(kind, zero.Number.Kind);
            Assert.HasCount(1, query.Blocks.Select(block => block.Slots[output.Slot]).OfType<ColumnSlot>());
        }
    }

    [TestMethod]
    public void Plan_TotalWithAFixedZero_KnowsTheDatatypeFromTheOntologyToo()
    {
        RelationalQuery query = Plan("SELECT (SUM(COALESCE(?r, 0)) AS ?t) { ?s ex:motto ?m OPTIONAL { ?s ex:rate ?r } }").Query!;

        int slot = ((AggregateOutput)query.Projection.Single()).Slot;
        Assert.AreEqual(NumberKind.Real, query.Blocks.Select(block => block.Slots[slot]).OfType<NumberSlot>().Single().Number.Kind);
    }

    [TestMethod]
    [DataRow("decimal")]
    [DataRow("double")]
    [DataRow("float")]
    [DataRow("int")]
    [DataRow("long")]
    public void Plan_TotalWithAFixedZero_HasTheDatatypeOfTheTotalWithoutIt(string datatype)
    {
        QuestionPlanner planner = CreatePlanner(Tables.Replace("rr:datatype xsd:integer", $"rr:datatype xsd:{datatype}", StringComparison.Ordinal));

        Assert.AreEqual(DatatypeOf("SUM(?n)"), DatatypeOf("SUM(COALESCE(?n, 0))"));

        string? DatatypeOf(string total) =>
            ((LiteralShape)Plan($"SELECT ({total} AS ?t) {{ ?s ex:motto ?m OPTIONAL {{ ?s ex:size ?n }} }}", planner).Variables.Single().Sources.Single().Shape).Datatype;
    }

    // The largest one is answered as it is, so an xsd:integer 0 must not turn into an xsd:decimal.
    [TestMethod]
    [DataRow("SUM(COALESCE(?n, 0.5))", "What stands in SUM(...)")]
    [DataRow("MAX(COALESCE(?n, 0.5))", "What stands in MAX(...)")]
    [DataRow("SUM(DISTINCT COALESCE(?n, 0.5))", "What stands in SUM(...)")]
    public void Plan_NumbersThatCannotShareASlot_AreRefusedInTheWordsOfTheQuestion(string calculation, string expected)
    {
        QuestionException exception = Assert.ThrowsExactly<QuestionException>(() => Plan($"SELECT ({calculation} AS ?t) {{ ?s ex:motto ?m OPTIONAL {{ ?s ex:size ?n }} }}"));

        Assert.StartsWith(expected, exception.Message);
    }

    [TestMethod]
    [DataRow("IF({0} = ?n, 1, 2)", "too large")]
    [DataRow("CONCAT(IF(?n > 1, ?m, 'b'), {0})", "different cases")]
    public void Plan_CasesThatMultiply_AreRefusedInsteadOfFillingTheMemory(string pattern, string expected)
    {
        string value = Enumerable.Range(0, 40).Aggregate(pattern.StartsWith("IF", StringComparison.Ordinal) ? "IF(1 / ?n = 1, 1, 2)" : "IF(1 / ?n = 1, ?m, 'c')", (inner, number) => string.Format(pattern, inner).Replace("?n > 1", $"?n > {number}", StringComparison.Ordinal));

        QuestionException exception = Assert.ThrowsExactly<QuestionException>(() => Plan($"SELECT ?s {{ ?s ex:size ?n ; ex:motto ?m BIND({value} AS ?v) }}"));

        Assert.Contains(expected, exception.Message);
    }

    [TestMethod]
    [DataRow("?s ex:kind 'small'@en", true)]
    [DataRow("?s ex:kind 5", true)]
    [DataRow("?s ex:kind ex:Retail", true)]
    [DataRow("?s ex:kind 'small'", false)]
    [DataRow("?s ex:kind 6", false)]
    [DataRow("?s ex:kind ex:Wholesale", false)]
    [DataRow("?s ex:kind ?k FILTER(?k > 5)", false)]
    [DataRow("?s ex:kind ?k FILTER(?k > 4)", true)]
    [DataRow("<x:/company> ex:slogan ?t", true)]
    [DataRow("<x:/other> ex:slogan ?t", false)]
    public void Plan_ConstantInTheMapping_IsDecidedBeforeTheDatabase(string where, bool canMatch)
    {
        QuestionPlan plan = Plan($"SELECT * {{ {where} }}");

        Assert.AreEqual(canMatch, plan.Query is not null);
        Assert.IsTrue(plan.Query is null || plan.Query.Blocks.SelectMany(block => block.Conditions).All(condition => condition is HasValue));
    }

    [TestMethod]
    public void Answer_Constants_AreTheTermsOfTheMapping()
    {
        QuestionPlan plan = Plan("SELECT ?s ?t { ?s ex:slogan ?t }");

        IReadOnlyList<RdfTerm?> answer = QuestionAnswerer.Answer(plan, new FakeSession([0L, "Hi"]), CancellationToken.None).Single();

        CollectionAssert.AreEqual(new RdfTerm[] { new Iri("x:/company"), new Literal("Hi", Vocabulary.RdfLangString, "en") }, answer.ToArray());
    }

    // A kiosk whose column says "tea" would otherwise have that ware twice.
    [TestMethod]
    public void Plan_ConstantThatAColumnCanRepeat_CountsOnce()
    {
        SelectBlock[] blocks = [.. Plan("SELECT (COUNT(?w) AS ?n) { ?s ex:ware ?w }").Query!.Blocks];

        Assert.HasCount(2, blocks);
        NoneExist absent = blocks.SelectMany(block => block.Conditions).OfType<NoneExist>().Single();
        Assert.IsTrue(absent.Conditions.OfType<Comparison>().Any(comparison => comparison is { Left: ColumnOperand { Column.Column: "KID" }, Right: ColumnOperand { Column.Column: "KID" } }));
    }

    [TestMethod]
    [DataRow("?n + ?n", "?{0} + ?{0}")]
    [DataRow("CONCAT(?m, ?m)", "CONCAT(?{0}, ?{0})")]
    [DataRow("CONCAT(\"a\", \"a\")", "CONCAT(?{0}, ?{0})")]
    public void Plan_ValueThatDoublesAgainAndAgain_IsRefusedInsteadOfFillingTheMemory(string first, string next)
    {
        string binds = string.Concat(Enumerable.Range(1, 60).Select(number => $"BIND({string.Format(next, $"v{number - 1}")} AS ?v{number}) "));

        QuestionException exception = Assert.ThrowsExactly<QuestionException>(() => Plan($"SELECT ?s {{ ?s ex:size ?n ; ex:motto ?m BIND({first} AS ?v0) {binds} }}"));

        Assert.Contains("too large", exception.Message);
    }

    [TestMethod]
    public void Answer_FixedValuesFromBind_AreSortedAndNamed()
    {
        QuestionPlan plan = Plan("SELECT ?kind { { ?p a ex:Store BIND(\"store\" AS ?kind) } UNION { ?p a ex:Person BIND(\"person\" AS ?kind) } } ORDER BY ?kind");

        IReadOnlyList<RdfTerm?>[] answers = [.. QuestionAnswerer.Answer(plan, new FakeSession([0L], [1L]), CancellationToken.None)];

        CollectionAssert.AreEqual(new RdfTerm[] { new Literal("person"), new Literal("store") }, answers.Select(answer => answer[0]).ToArray());
        CollectionAssert.AreEqual(new int?[] { 1, 0 }, plan.Query!.Blocks.Select(block => block.Slots.OfType<ConstantSlot>().First().Number).ToArray());
    }

    [TestMethod]
    public void Answer_ValuesOfTwoShapes_KeepTheirOwnDatatypes()
    {
        QuestionPlan plan = Plan("SELECT ?note { ?s ex:note ?note }");
        FakeSession session = new([null, "free"], [new DateOnly(2025, 1, 2), null]);

        RdfTerm?[] notes = QuestionAnswerer.Answer(plan, session, CancellationToken.None).Select(answer => answer[0]).ToArray();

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
            (new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc), new Literal("2025-01-02T03:04:05Z", Vocabulary.XsdDateTime)),
            (new DateTimeOffset(2025, 1, 2, 3, 4, 5, TimeSpan.Zero), new Literal("2025-01-02T03:04:05Z", Vocabulary.XsdDateTime)),
            (new DateTimeOffset(2025, 1, 2, 3, 4, 5, 250, new TimeSpan(-9, -30, 0)), new Literal("2025-01-02T03:04:05.25-09:30", Vocabulary.XsdDateTime)),
            (new byte[] { 1, 255 }, new Literal("01FF", Vocabulary.XsdHexBinary)),
        ];

        foreach ((object value, Literal expected) in cases)
        {
            Assert.AreEqual(expected, new LiteralShape(null, null).CreateTerm([value]));
        }

        Assert.AreEqual(new Literal("Hi", Vocabulary.RdfLangString, "en"), new LiteralShape(null, "en").CreateTerm(["Hi"]));
    }

    [TestMethod]
    public void Plan_Calculation_CountsMatchesAndNotEqualValues()
    {
        RelationalQuery query = Plan("SELECT (COUNT(?x) AS ?n) (AVG(?x) AS ?a) { ?s ex:size ?x }").Query!;

        // The rows must differ by thing as well as by size, or two stores of one size would count once.
        Assert.HasCount(2, query.Blocks.Single().Slots);
        Assert.IsEmpty(query.Grouping!);
        Assert.AreEqual(new RowCountOutput(), query.Projection[0]);
    }

    [TestMethod]
    public void Answer_CalculationResults_HaveTheRightDatatype()
    {
        QuestionPlan plan = Plan("SELECT (COUNT(*) AS ?n) (SUM(?x) AS ?t) (AVG(?x) AS ?a) (MAX(?x) AS ?m) { ?s ex:size ?x }");

        IReadOnlyList<RdfTerm?> full = QuestionAnswerer.Answer(plan, new FakeSession([2L, 5L, 2.5m, 4L]), CancellationToken.None).Single();
        IReadOnlyList<RdfTerm?> empty = QuestionAnswerer.Answer(plan, new FakeSession([0L, null, null, null]), CancellationToken.None).Single();

        Literal zero = new("0", Vocabulary.XsdInteger);
        CollectionAssert.AreEqual(
            new RdfTerm[] { new Literal("2", Vocabulary.XsdInteger), new Literal("5", Vocabulary.XsdInteger), new Literal("2.5", Vocabulary.XsdDecimal), new Literal("4", Vocabulary.XsdInteger) },
            full.ToArray());
        CollectionAssert.AreEqual(new RdfTerm?[] { zero, zero, zero, null }, empty.ToArray());
    }

    [TestMethod]
    [DataRow("integer", "integer", "decimal")]
    [DataRow("long", "integer", "decimal")]
    [DataRow("int", "integer", "decimal")]
    [DataRow("short", "integer", "decimal")]
    [DataRow("byte", "integer", "decimal")]
    [DataRow("nonNegativeInteger", "integer", "decimal")]
    [DataRow("positiveInteger", "integer", "decimal")]
    [DataRow("nonPositiveInteger", "integer", "decimal")]
    [DataRow("negativeInteger", "integer", "decimal")]
    [DataRow("unsignedLong", "integer", "decimal")]
    [DataRow("unsignedInt", "integer", "decimal")]
    [DataRow("unsignedShort", "integer", "decimal")]
    [DataRow("unsignedByte", "integer", "decimal")]
    [DataRow("decimal", "decimal", "decimal")]
    [DataRow("float", "double", "double")]
    [DataRow("double", "double", "double")]
    public void Plan_EveryNumberDatatype_CountsAsANumber(string datatype, string ofTotal, string ofAverage)
    {
        const string Xsd = "http://www.w3.org/2001/XMLSchema#";
        QuestionPlanner planner = CreatePlanner(Tables.Replace("\"Size\" ; rr:datatype xsd:integer", $"\"Size\" ; rr:datatype xsd:{datatype}", StringComparison.Ordinal));
        ColumnOperand size = new(new("t0", "Size"));

        Condition[] above = [.. Plan("SELECT ?s { ?s ex:size ?n FILTER(?n > 100) }", planner).Query!.Blocks.Single().Conditions];
        Condition[] same = [.. Plan($"SELECT ?s {{ ?s ex:size \"5\"^^<{Xsd}{datatype}> }}", planner).Query!.Blocks.Single().Conditions];
        QuestionPlan product = Plan("SELECT ?t { ?s ex:size ?n BIND(?n * ?n AS ?t) }", planner);
        QuestionPlan totals = Plan("SELECT (SUM(?n) AS ?t) (AVG(?n) AS ?a) (SUM(?n * ?n) AS ?p) { ?s ex:size ?n }", planner);

        Assert.Contains(new Comparison(size, ComparisonOperator.Greater, new ValueOperand(100L)), above);
        Assert.IsTrue(same.OfType<Comparison>().Any(comparison => comparison.Left == size && comparison.Right is ValueOperand { Value: not string }));
        Assert.AreEqual(Xsd + ofTotal, ((LiteralShape)product.Variables.Single().Sources.Single().Shape).Datatype);
        CollectionAssert.AreEqual(
            new[] { Xsd + ofTotal, Xsd + ofAverage, Xsd + ofTotal },
            totals.Variables.Select(variable => ((LiteralShape)variable.Sources.Single().Shape).Datatype).ToArray());
    }

    [TestMethod]
    [DataRow("", 1)]
    [DataRow("GROUP BY ?x", 0)]
    [DataRow("LIMIT 0", 0)]
    [DataRow("OFFSET 1", 0)]
    public void Answer_CountOfTheImpossible_IsZeroUnlessGrouped(string ending, int expected)
    {
        QuestionPlan plan = Plan($"SELECT (COUNT(*) AS ?n) {{ <x:/other/7> ex:size ?x }} {ending}");

        Assert.IsNull(plan.Query);
        Assert.HasCount(expected, QuestionAnswerer.Answer(plan, new FakeSession(), CancellationToken.None));
    }

    [TestMethod]
    public void Plan_CountOfAnOptionalVariable_CountsOnlyValues()
    {
        RelationalQuery query = Plan("SELECT (COUNT(?x) AS ?n) (COUNT(*) AS ?all) { ?s a ex:Store OPTIONAL { ?s ex:size ?x } }").Query!;

        Assert.IsInstanceOfType<AggregateOutput>(query.Projection[0]);
        Assert.AreEqual(new RowCountOutput(), query.Projection[1]);
    }

    [TestMethod]
    public void Answer_OptionalThatNeverFits_LeavesTheVariableWithoutAValue()
    {
        QuestionPlan plan = Plan("SELECT ?x { ?s a ex:Store OPTIONAL { ?s ex:size ?x , \"text\" } }");

        Assert.IsNull(QuestionAnswerer.Answer(plan, new FakeSession(new object?[] { null }), CancellationToken.None).Single()[0]);
    }

    [TestMethod]
    public void Plan_OrderDistinctAndPaging_AreCarriedOver()
    {
        RelationalQuery query = Plan("SELECT DISTINCT ?n { ?s ex:size ?n } ORDER BY DESC(?n) LIMIT 3 OFFSET 2").Query!;

        Assert.IsTrue(query.IsDistinct);
        Assert.AreEqual((2L, 3L), (query.Offset, query.Limit));
        Assert.AreEqual(new OutputOrder(query.Projection.Single(), true), query.Order.Single());
        Assert.IsNull(query.Grouping);
    }

    [TestMethod]
    public void Plan_Minus_LeavesOutRowsWithTheSameSharedValues()
    {
        SelectBlock block = Plan("SELECT ?s { ?s ex:size ?n MINUS { ?s ex:size 5 ; ex:motto ?m } }").Query!.Blocks.Single();

        NoneExist absent = block.Conditions.OfType<NoneExist>().Single();
        CollectionAssert.AreEqual(new[] { "t1", "t2" }, absent.Tables.Select(use => use.Alias).ToArray());
        Assert.Contains(new Comparison(new ColumnOperand(new("t0", "SID")), ComparisonOperator.Equal, new ColumnOperand(new("t1", "SID"))), absent.Conditions);
    }

    [TestMethod]
    public void Plan_Exists_AsksForARowOfAnotherTable()
    {
        SelectBlock block = Plan("SELECT ?s { ?s ex:size ?n FILTER EXISTS { ?s ex:motto ?m } }").Query!.Blocks.Single();

        NoneExist absent = (NoneExist)block.Conditions.OfType<Not>().Single().Condition;
        Assert.AreEqual("Store", absent.Tables.Single().Table.Name);
    }

    // NOT EXISTS would leave out everything in the first of these. The others share a variable that has no value on one of the sides,
    // that only a group around the MINUS knows, or that can never be the same.
    [TestMethod]
    [DataRow("?s ex:size ?n MINUS { ?t ex:motto ?m }")]
    [DataRow("MINUS { ?s ex:motto ?m } ?s ex:size ?n")]
    [DataRow("?s ex:size ?n { ?t ex:motto ?m MINUS { ?s ex:size 5 } }")]
    [DataRow("?s ex:size ?n MINUS { ?s ex:motto ?n }")]
    public void Plan_MinusThatSharesNothing_LeavesNothingOut(string where)
    {
        SelectBlock[] blocks = [.. Plan($"SELECT * {{ {where} }}").Query!.Blocks];

        Assert.IsNotEmpty(blocks);
        Assert.IsFalse(blocks.SelectMany(block => block.Conditions).OfType<NoneExist>().Any());
    }

    [TestMethod]
    [DataRow("?s ex:size ?n VALUES ?n { 5 7 }")]
    [DataRow("VALUES ?n { 5 7 } ?s ex:size ?n")]
    public void Plan_Values_ReachTheDatabaseAsParameters(string where)
    {
        SelectBlock[] blocks = [.. Plan($"SELECT ?s {{ {where} }}").Query!.Blocks];

        object[] values = [.. blocks.SelectMany(block => block.Conditions).OfType<Comparison>().SelectMany(item => new[] { item.Left, item.Right }).OfType<ValueOperand>().Select(operand => operand.Value)];
        CollectionAssert.AreEquivalent(new object[] { 5L, 7L }, values);
    }

    // UNDEF asks nothing of its variable, and a value of another kind can never match.
    [TestMethod]
    public void Plan_ValuesWithUndef_MakesOneBlockForEachRowThatCanMatch()
    {
        SelectBlock[] blocks = [.. Plan("SELECT * { ?s ex:size ?n VALUES (?s ?n) { (<x:/party/1> UNDEF) (UNDEF 5) (UNDEF 'five') } }").Query!.Blocks];

        Assert.HasCount(2, blocks);
        Assert.IsTrue(blocks.All(block => block.Conditions.OfType<Comparison>().Count() == 1));
    }

    [TestMethod]
    [DataRow("SELECT ?x { ?s ex:size ?n }", "No statement in the question mentions ?x")]
    [DataRow("SELECT ?n { ?s ex:size ?n FILTER(?x > 1) }", "No statement in the question mentions ?x")]
    [DataRow("SELECT ?n { ?s ex:weight ?n }", "link no table to weight")]
    [DataRow("SELECT ?s (COUNT(*) AS ?n) { ?s ex:size ?x }", "?s can be answered or sorted by only if it is in GROUP BY")]
    [DataRow("SELECT (COUNT(*) AS ?n) { ?s ex:size ?x } ORDER BY ?x", "?x can be answered or sorted by only if")]
    [DataRow("SELECT * { ?s ex:size ?x } GROUP BY ?s", "?x can be answered or sorted by only if")]
    [DataRow("SELECT (COUNT(*) AS ?s) { ?s ex:size ?x }", "?s is already used")]
    [DataRow("SELECT (COUNT(*) AS ?n) (SUM(?x) AS ?n) { ?s ex:size ?x }", "?n is already used")]
    [DataRow("SELECT (SUM(?y) AS ?n) { ?s ex:size ?x }", "mentions ?y")]
    [DataRow("SELECT (COUNT(*) AS ?n) { ?s ex:size ?x } GROUP BY ?y", "mentions ?y")]
    [DataRow("SELECT (SUM(?s) AS ?n) { ?s ex:size ?x }", "Only COUNT works on things")]
    [DataRow("SELECT (AVG(?m) AS ?n) { ?s ex:motto ?m }", "does not hold numbers")]
    [DataRow("SELECT (MAX(?m) AS ?n) { ?s ex:note ?m }", "different kinds of columns")]
    [DataRow("SELECT (COUNT(DISTINCT ?l) AS ?n) { ?l a ex:Line }", "different kinds of columns")]
    [DataRow("SELECT * { OPTIONAL { ?s ex:size ?x } }", "not in OPTIONAL")]
    [DataRow("SELECT * { ?s ex:size ?x OPTIONAL { } }", "not in OPTIONAL")]
    [DataRow("SELECT * { <x:/party/1> ex:size 5 OPTIONAL { ?s ex:size ?x } }", "outside OPTIONAL")]
    [DataRow("SELECT * { ?s ex:size ?x { ?s ex:note ?n FILTER(?x > 1) } }", "Move the FILTER")]
    [DataRow("SELECT * { ?s ex:size ?x OPTIONAL { ?s ex:note ?n OPTIONAL { ?t ex:size ?x } } }", "?x is used in an inner group and outside it")]
    [DataRow("SELECT * { ?s ex:size ?x FILTER NOT EXISTS { ?s ex:note ?n FILTER(?y > 1) } }", "mentions ?y")]
    [DataRow("SELECT ?s (COUNT(*) AS ?n) { ?s ex:size ?x } GROUP BY ?s HAVING(COUNT(*) > \"many\")", "of another kind")]
    [DataRow("SELECT (COUNT(*) AS ?n) { ?s ex:size ?x } HAVING(COUNT(*) > 1)", "HAVING needs GROUP BY")]
    [DataRow("SELECT ?s (COUNT(*) AS ?n) { ?s ex:size ?x } GROUP BY ?s HAVING(SUM(?y) > 1)", "mentions ?y")]
    [DataRow("SELECT ?t { ?s a ?t }", "asking for the class")]
    [DataRow("SELECT ?n { ?s ex:size ?n FILTER(?n) }", "is no condition")]
    [DataRow("SELECT ?n { ?s ex:size ?n BIND(?n > 1 AS ?b) }", "only as a condition")]
    [DataRow("SELECT ?n { ?s ex:size ?n FILTER(STR(?s) = \"x:/party/1\") }", "supports STR only for texts")]
    [DataRow("SELECT ?n { ?s ex:note ?n FILTER(?n + 1 > 2) }", "that the ontology files call numbers")]
    [DataRow("SELECT ?n { ?s ex:size ?n FILTER(YEAR(?s) = 1 || YEAR(?o) = 1) ?s ex:note ?o }", "that the ontology files call dates")]
    [DataRow("SELECT ?n { ?s ex:size ?n BIND(79228162514264337593543950335 * 2 AS ?m) }", "too large")]
    [DataRow("SELECT ?s (?n * 2 AS ?m) (COUNT(*) AS ?c) { ?s ex:size ?n } GROUP BY ?s", "?m can be answered or sorted by only")]
    [DataRow("SELECT ?n { ?s ex:size ?n BIND(1 AS ?n) }", "Choose another name")]
    [DataRow("SELECT ?n { BIND(LCASE(?m) AS ?n) ?s ex:motto ?m }", "Move the BIND below")]
    [DataRow("SELECT ?n { ?s ex:size ?n { BIND(1 AS ?b) } }", "not in OPTIONAL, MINUS, BIND or VALUES")]
    [DataRow("SELECT ?n { VALUES ?n { 1 } }", "not in OPTIONAL, MINUS, BIND or VALUES")]
    [DataRow("SELECT * { ?s ex:size ?x { ?s ex:note ?n VALUES ?x { UNDEF } FILTER(?x > 1) } }", "may have none inside")]
    [DataRow("SELECT ?n { ?s ex:size ?n MINUS { MINUS { ?s ex:size 1 } } }", "not in OPTIONAL, MINUS, BIND or VALUES")]
    [DataRow("SELECT ?n { ?s ex:size ?n MINUS { ?s ex:note ?m FILTER(?n > 1) } }", "inside MINUS cannot see ?n")]
    [DataRow("SELECT ?c { ?s ex:size ?n MINUS { ?s ex:note ?c } }", "No statement in the question mentions ?c")]
    [DataRow("SELECT ?n { ?s ex:size ?n FILTER NOT EXISTS { ?s ex:motto ?m MINUS { ?s ex:note ?o } } }", "MINUS inside NOT EXISTS cannot use ?s")]
    [DataRow("SELECT * { ?s ex:size ?x { { ?s ex:note ?n } UNION { ?s ex:size ?x } MINUS { ?x2 ex:size ?x } } }", "may have none inside")]
    [DataRow("SELECT * { ?s ex:size ?x { ?s ex:note ?n BIND(?x AS ?y) } }", "Move the BIND below")]
    [DataRow("SELECT ?n { ?s ex:size ?n BIND(EXISTS { ?s ex:motto ?m } AS ?b) }", "EXISTS and NOT EXISTS only in FILTER")]
    [DataRow("SELECT (EXISTS { ?s ex:motto ?m } AS ?b) { ?s ex:size ?n }", "EXISTS and NOT EXISTS only in FILTER")]
    [DataRow("SELECT (SUM(IF(EXISTS { ?s ex:motto ?m }, 1, 0)) AS ?b) { ?s ex:size ?n }", "EXISTS and NOT EXISTS only in FILTER")]
    [DataRow("SELECT ?n { ?s ex:size ?n FILTER(IF(EXISTS { ?s ex:motto ?m }, true, false)) }", "EXISTS and NOT EXISTS only in FILTER")]
    [DataRow("SELECT ?n { ?s ex:size ?n FILTER(COALESCE(NOT EXISTS { ?s ex:motto ?m })) }", "EXISTS and NOT EXISTS only in FILTER")]
    [DataRow("SELECT ?n { ?s ex:size ?n FILTER(EXISTS { ?s ex:motto ?m } = true) }", "EXISTS and NOT EXISTS only in FILTER")]
    [DataRow("SELECT ?n { ?s ex:size ?n FILTER(!(?n + EXISTS { ?s ex:motto ?m } > 1)) }", "EXISTS and NOT EXISTS only in FILTER")]
    [DataRow("SELECT ?n { ?s ex:size ?n FILTER EXISTS { ?s ex:motto ?m MINUS { ?s ex:note ?o } } }", "MINUS inside EXISTS cannot use ?s")]
    [DataRow("SELECT ?n { ?s ex:size ?n FILTER EXISTS { } }", "not in OPTIONAL, MINUS, BIND or VALUES")]
    [DataRow("SELECT * { ?s ex:size ?x OPTIONAL { ?s ex:motto ?m } FILTER EXISTS { ?t ex:size ?y BIND(1 AS ?m) } }", "Choose another name")]
    [DataRow("SELECT * { ?s ex:size ?x { { ?s ex:note ?n } UNION { ?s ex:size ?x } FILTER EXISTS { ?s ex:size ?x } } }", "may have none inside")]
    [DataRow("SELECT * { ?s ex:size ?x { { ?s ex:note ?n } UNION { ?s ex:size ?x } FILTER NOT EXISTS { ?s ex:size ?x } } }", "may have none inside")]
    [DataRow("SELECT * { ?s ex:size ?x { ?s ex:note ?n FILTER EXISTS { ?s a ex:Store FILTER EXISTS { ?s ex:size ?x } } } }", "?x is used in an inner group and outside it")]
    [DataRow("SELECT * { ?s ex:size ?x { ?s ex:note ?n FILTER NOT EXISTS { ?s a ex:Store FILTER NOT EXISTS { ?s ex:size ?x } } } }", "?x is used in an inner group and outside it")]
    [DataRow("SELECT * { ?s ex:size ?x { { ?s ex:note ?n } UNION { ?s ex:size ?x } FILTER(?x > 1) } }", "may have none inside")]
    [DataRow("SELECT * { ?s ex:size ?x { { ?s ex:note ?n } UNION { ?s ex:size ?x } BIND(?x AS ?y) } }", "may have none inside")]
    [DataRow("SELECT (MAX(?k) AS ?m) { ?s ex:size ?x BIND(1 AS ?k) }", "Only COUNT works on it")]
    [DataRow("SELECT DISTINCT ?n { ?s ex:size ?n } ORDER BY ?s", "With DISTINCT, ?s")]
    [DataRow("SELECT * { <x:/party/1> ex:size 5 }", "with a variable in it")]
    [DataRow("SELECT * { <x:/party/1> ex:owner/ex:note 5 }", "with a variable in it")]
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
                .Contains(new Comparison(new ColumnOperand(new("t0", "SID")), ComparisonOperator.Equal, new ValueOperand($"{index}"), AreKeys: true)));

        Assert.IsTrue(isRight.All(right => right));
    }

    private static QuestionPlanner CreatePlanner(string tables = Tables)
    {
        OntologyGraph graph = OntologyText.Merge(Meaning, tables);
        return new QuestionPlanner(OntologyModel.Build(graph), R2rmlReader.Read(graph));
    }

    private QuestionPlan Plan(string query) => Plan(query, _planner);

    private static QuestionPlan Plan(string query, QuestionPlanner planner) =>
        planner.Plan(SparqlParser.Parse("PREFIX ex: <http://example.com/> PREFIX xsd: <http://www.w3.org/2001/XMLSchema#> " + query));

    private sealed class FakeSession(params object?[][] rows) : IDatabaseSession
    {
        public bool HoldsTexts(TableName table, string column) => false;

        public IReadOnlyList<DatabaseColumn> ReadColumns() => [];

        public DatabaseKeys ReadKeys() => throw new NotSupportedException();

        public DatabaseStatement Explain(RelationalQuery query) => throw new NotSupportedException();

        public IEnumerable<IReadOnlyList<object?>> Run(RelationalQuery query, CancellationToken cancellationToken) => rows;

        public void Dispose()
        {
        }
    }
}
