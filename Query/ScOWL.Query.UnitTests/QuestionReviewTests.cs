namespace ScOWL.Query;

[TestClass]
public sealed class QuestionReviewTests
{
    [TestMethod]
    [DataRow("SELECT ?a { ?a p:p ?b FILTER(?c > 1 && ?b > 1) }", "?c")]
    [DataRow("SELECT ?a { ?a p:p ?b FILTER(?c IN (1, 2) && ?b > 1) }", "?c")]
    [DataRow("SELECT ?a { ?a p:p ?b OPTIONAL { ?x p:q ?b } }", "?x")]
    [DataRow("SELECT ?a { ?a p:p ?b FILTER(?b > 1) FILTER NOT EXISTS { ?x p:q 1 } }", "?x")]
    [DataRow("SELECT ?a { { ?a p:p ?b FILTER(?b > 1) } UNION { ?a p:p ?x } }", "?x")]
    [DataRow("SELECT ?a { ?a p:p ?b BIND(?b + 1 AS ?x) }", "?x")]
    public void FindDoubts_VariableMentionedOnce_IsNamed(string question, string expected)
    {
        string doubt = QuestionReview.FindDoubts(SparqlParser.Parse(Prefix + question)).Single();

        Assert.StartsWith(expected + " is mentioned only once", doubt);
    }

    [TestMethod]
    [DataRow("SELECT * { ?a p:p ?b }")]
    [DataRow("SELECT ?a { ?a p:p ?b } ORDER BY ?b")]
    [DataRow("SELECT (COUNT(?a) AS ?n) { ?a p:p ?b } GROUP BY ?b")]
    [DataRow("SELECT (SUM(?b * 2) AS ?n) { ?a p:p ?b ; p:q 1 . ?a p:r 2 }")]
    [DataRow("SELECT ?b (COUNT(*) AS ?n) { ?a p:p ?b ; p:q 1 } GROUP BY ?b HAVING(COUNT(?a) > 1)")]
    [DataRow("SELECT (LCASE(?b) AS ?small) { ?a p:p ?b ; p:q 1 }")]
    [DataRow("SELECT ?a { ?a p:p ?b VALUES ?b { 1 2 } }")]
    [DataRow("SELECT ?a { ?a p:p ?b MINUS { ?a p:q ?b } }")]
    [DataRow("SELECT ?a { ?a p:p 1 FILTER NOT EXISTS { ?a p:q 1 } }")]
    public void FindDoubts_QuestionWithoutAMistake_HasNone(string question) =>
        Assert.IsEmpty(QuestionReview.FindDoubts(SparqlParser.Parse(Prefix + question)));

    [TestMethod]
    public void FindDoubts_MinusWithAMisspelledVariable_ShowsBothSides()
    {
        IReadOnlyList<string> doubts = QuestionReview.FindDoubts(SparqlParser.Parse(Prefix + "SELECT ?customer { ?customer p:p 1 MINUS { ?custmer p:q 2 } }"));

        Assert.HasCount(2, doubts);
        Assert.AreEqual("MINUS shares no variable with what stands before it, so it takes nothing away. Inside it: ?custmer. Before it: ?customer.", doubts[0]);
        Assert.StartsWith("?custmer is mentioned only once", doubts[1]);
    }

    [TestMethod]
    public void FindDoubts_MinusInsideAnotherGroup_IsFoundToo()
    {
        const string Question = "SELECT ?a ?b { ?a p:p ?b OPTIONAL { ?a p:q ?b MINUS { ?x p:q ?x } } }";

        Assert.StartsWith("MINUS shares no variable", QuestionReview.FindDoubts(SparqlParser.Parse(Prefix + Question)).Single());
    }

    private const string Prefix = "PREFIX p: <http://example.com/> ";
}
