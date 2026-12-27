using ScOWL.Databases.Abstractions;
using ScOWL.Rdf;

namespace ScOWL.Query;

[TestClass]
public sealed class SparqlParserTests
{
    [TestMethod]
    public void Parse_EverySupportedPart_IsUnderstood()
    {
        Question question = SparqlParser.Parse("""
            PREFIX ex: <http://example.com/>
            BASE <http://base.example/>
            select distinct ?name $total where {
                ?order a ex:Order ; ex:total ?total , 5 ; ex:by <who> .
                filter (?total >= 10 && ?name != "x"@en) .
                ?order ex:name ?name
                FILTER(1 < ?total)
            } order by desc(?total) asc(?name) ?name offset 20 limit 10
            """);

        CollectionAssert.AreEqual(new[] { "name", "total" }, question.Variables.ToArray());
        Assert.IsTrue(question.IsDistinct);
        Assert.HasCount(5, question.Where.Elements);
        Assert.AreEqual(new Pattern(new Variable("order"), Vocabulary.RdfType, new Known(new Iri("http://example.com/Order"))), question.Where.Elements[0]);
        Assert.AreEqual(new Known(new Iri("http://base.example/who")), ((Pattern)question.Where.Elements[3]).Object);
        Assert.AreEqual(new Filter(new Variable("name"), ComparisonOperator.NotEqual, new Known(new Literal("x", Vocabulary.RdfLangString, "en"))), question.Where.Filters[1]);
        Assert.HasCount(3, question.Where.Filters);
        Assert.AreEqual(new VariableOrder("total", true), question.Order[0]);
        Assert.AreEqual((20L, 10L), (question.Offset, question.Limit));
    }

    [TestMethod]
    public void Parse_Calculations_KeepTheirPlaceAmongTheAnswers()
    {
        Question question = SparqlParser.Parse("SELECT ?s (count(*) as ?n) (SUM(DISTINCT ?o) AS ?t) { ?s <p:p> ?o } GROUP BY ?s ORDER BY DESC(?n)");

        CollectionAssert.AreEqual(new[] { "s", "n", "t" }, question.Variables.ToArray());
        CollectionAssert.AreEqual(
            new[] { new Calculation("n", AggregateFunction.Count, null, false), new Calculation("t", AggregateFunction.Sum, "o", true) },
            question.Calculations.ToArray());
        CollectionAssert.AreEqual(new[] { "s" }, question.GroupBy.ToArray());
    }

    [TestMethod]
    public void Parse_InnerGroups_KeepTheirPlace()
    {
        Question question = SparqlParser.Parse("""
            SELECT * {
                ?a <p:p> ?b OPTIONAL { ?a <p:q> ?c FILTER(?c > 1) } .
                { ?a <p:r> ?d } UNION { ?a <p:s> ?e }
                FILTER NOT EXISTS { ?a <p:t> ?hidden }
            } GROUP BY ?a HAVING (COUNT(*) > 1 && SUM(?b) < 5)
            """);

        CollectionAssert.AreEqual(new[] { typeof(Pattern), typeof(Optional), typeof(Alternatives) }, question.Where.Elements.Select(element => element.GetType()).ToArray());
        Assert.HasCount(1, ((Optional)question.Where.Elements[1]).Group.Filters);
        Assert.HasCount(2, ((Alternatives)question.Where.Elements[2]).Branches);
        Assert.IsInstanceOfType<NotExists>(question.Where.Filters.Single());
        CollectionAssert.AreEqual(new[] { "a", "b", "c", "d", "e" }, question.Variables.ToArray());
        Assert.HasCount(2, question.GroupFilters);
    }

    [TestMethod]
    public void Parse_HostileNesting_IsRefusedInsteadOfEndingTheProcess()
    {
        string text = "SELECT * " + new string('{', 100_000);

        Assert.Contains("nested more than 50 deep", Assert.ThrowsExactly<QuestionException>(() => SparqlParser.Parse(text)).Message);
    }

    [TestMethod]
    public void Parse_Star_MeansEveryVariable()
    {
        CollectionAssert.AreEqual(new[] { "a", "b" }, SparqlParser.Parse("SELECT * { ?a <p:p> ?b . ?b <p:q> ?a }").Variables.ToArray());
    }

    [TestMethod]
    [DataRow("DELETE WHERE { ?s ?p ?o }", "ScOWL only reads")]
    [DataRow("INSERT DATA { <a:a> <b:b> 1 }", "ScOWL only reads")]
    [DataRow("ASK { ?s <p:p> 1 }", "does not support ASK")]
    [DataRow("SELECT ?s { ?s <p:p> 1 MINUS { ?s <p:q> 1 } }", "does not support MINUS")]
    [DataRow("SELECT ?s { ?s <p:p> 1 FILTER NOT (?s = 1) }", "expected EXISTS")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } GROUP BY ?s HAVING (?s > 1)", "?s is not a calculation")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } GROUP BY ?s HAVING (COUNT(*) > ?s)", "only a value here")]
    [DataRow("SELECT ?s { ?s ?p 1 }", "a variable as the property")]
    [DataRow("SELECT (STR(?s) AS ?n) { ?s <p:p> 1 }", "only the calculations COUNT")]
    [DataRow("SELECT (COUNT(?s)) { ?s <p:p> 1 }", "expected AS")]
    [DataRow("SELECT (SUM(*) AS ?n) { ?s <p:p> 1 }", "expected a variable")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } GROUP ?s", "expected BY")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } GROUP BY 1", "expected a variable to group by")]
    [DataRow("SELECT ?s { ?s <p:p> 1 FILTER regex(?s, 'a') }", "supports only NOT EXISTS, and comparisons")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER(?o = 1 || ?o = 2) }", "does not support ||")]
    [DataRow("SELECT ?s { ?s <p:p> [] }", "does not support blank nodes")]
    [DataRow("SELECT ?s { ?s <p:p> 1 . 1 <p:p> ?s }", "cannot be about a text or a number")]
    [DataRow("SELECT ?s { ?s <p:p> 1 ?s <p:q> 2 }", "expected '.' or '}'")]
    [DataRow("SELECT { ?s <p:p> 1 }", "expected * or a variable")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } nonsense", "expected the question to end here")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } ORDER ?s", "expected BY")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } ORDER BY 1", "expected a variable to sort by")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER(?o + 1) }", "expected one of = !=")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } LIMIT 99999999999999999999", "is too large")]
    [DataRow("nonsense", "expected SELECT")]
    public void Parse_UnsupportedPart_IsNamedAndRefused(string text, string expected)
    {
        QuestionException exception = Assert.ThrowsExactly<QuestionException>(() => SparqlParser.Parse(text));

        Assert.Contains(expected, exception.Message);
        Assert.StartsWith("The question, line 1, column", exception.Message);
    }
}
