namespace ScOWL.Query;

[TestClass]
public sealed class QuestionReviewTests
{
    [TestMethod]
    [DataRow("SELECT ?a { ?a p:p ?b FILTER(?c > 1 && ?b > 1) }", "?c never gets a value")]
    [DataRow("SELECT ?a { ?a p:p ?b FILTER(?c IN (1, 2) && ?b > 1) }", "?c never gets a value")]
    [DataRow("SELECT ?a { ?a p:p ?price OPTIONAL { ?a p:q ?x FILTER(?prise > 1 && ?price > ?x) } }", "?prise is mentioned only once, and there is also ?price.")]
    [DataRow("SELECT ?customer { ?customer p:p ?a . ?customer p:q ?a . ?cusotmer p:r ?a }", "?cusotmer is mentioned only once, and there is also ?customer.")]
    [DataRow("SELECT ?name { ?store p:p ?name . ?store p:q ?a . ?stroe p:r ?a }", "?stroe is mentioned only once, and there is also ?store.")]
    [DataRow("SELECT ?a { ?a p:p ?b FILTER NOT EXISTS { ?x p:q 1 } }", "NOT EXISTS shares no variable with what stands outside it, so it is true of every match or false of every match. Inside it: ?x. Outside it: ?a, ?b.")]
    [DataRow("SELECT ?a { ?a p:p ?b FILTER(!EXISTS { ?x p:q 1 }) }", "NOT EXISTS shares no variable with what stands outside it, so it is true of every match or false of every match. Inside it: ?x. Outside it: ?a, ?b.")]
    [DataRow("SELECT ?a { ?a p:p ?b FILTER(EXISTS { ?x p:q 1 } || ?b = 1) }", "EXISTS shares no variable with what stands outside it, so it is true of every match or false of every match. Inside it: ?x. Outside it: ?a, ?b.")]
    [DataRow("SELECT ?name { ?Store p:p ?name . ?store p:q ?a . ?store p:r ?a }", "?Store is mentioned only once, and there is also ?store.")]
    public void FindDoubts_ProbableMistake_IsNamed(string question, string expected)
    {
        string doubt = QuestionReview.FindDoubts(SparqlParser.Parse(Prefix + question)).Single();

        Assert.StartsWith(expected, doubt);
    }

    [TestMethod]
    [DataRow("SELECT ?name { ?store p:p ?name }")]
    [DataRow("SELECT ?name { ?order p:p ?name . ?name p:q ?order2 }")]
    [DataRow("SELECT ?a { ?a p:p ?b OPTIONAL { ?x p:q ?b } }")]
    [DataRow("SELECT ?a { ?a p:p ?b FILTER NOT EXISTS { ?x p:q ?a } }")]
    [DataRow("SELECT ?a { ?a p:p ?b FILTER EXISTS { ?x p:q ?a } }")]
    [DataRow("SELECT ?a { ?a p:p ?b FILTER NOT EXISTS { ?x p:q ?y FILTER(?y > ?b) } }")]
    [DataRow("SELECT ?a { ?a p:p ?b FILTER NOT EXISTS { ?a p:q ?x FILTER NOT EXISTS { ?b p:q ?y } } }")]
    [DataRow("SELECT ?a { ?a p:p ?b OPTIONAL { ?b p:q ?c FILTER NOT EXISTS { ?a p:q 1 } } }")]
    [DataRow("SELECT ?a { ?a p:p ?b BIND(?b + 1 AS ?x) }")]
    [DataRow("SELECT * { ?a p:p ?b }")]
    [DataRow("SELECT ?a { ?a p:p ?b } ORDER BY ?b")]
    [DataRow("SELECT (COUNT(?a) AS ?n) { ?a p:p ?b } GROUP BY ?b")]
    [DataRow("SELECT (SUM(?b * 2) AS ?n) { ?a p:p ?b ; p:q 1 . ?a p:r 2 }")]
    [DataRow("SELECT ?b (COUNT(*) AS ?n) { ?a p:p ?b ; p:q 1 } GROUP BY ?b HAVING(COUNT(?a) > 1)")]
    [DataRow("SELECT (LCASE(?b) AS ?small) { ?a p:p ?b ; p:q 1 }")]
    [DataRow("SELECT ?a { ?a p:p ?b VALUES ?b { 1 2 } }")]
    [DataRow("SELECT ?a { ?a p:p ?b MINUS { ?a p:q ?b } }")]
    [DataRow("SELECT ?a { ?a p:p/p:q ?path_1 }")]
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

    [TestMethod]
    public void FindDoubts_MinusAndExistsWithPaths_NameNoVariableOfThePaths()
    {
        const string Question = "SELECT ?a { ?a p:p/p:q ?b FILTER EXISTS { p:x p:p/p:q p:y } MINUS { ?x p:p/p:q ?y } }";

        string[] doubts = [.. QuestionReview.FindDoubts(SparqlParser.Parse(Prefix + Question))];

        Assert.AreEqual("MINUS shares no variable with what stands before it, so it takes nothing away. Inside it: ?x, ?y. Before it: ?a, ?b.", doubts[0]);
        Assert.IsFalse(doubts.Any(doubt => doubt.Contains("path ", StringComparison.Ordinal)), string.Join(' ', doubts));
    }

    private const string Prefix = "PREFIX p: <http://example.com/> ";
}
