using System.Globalization;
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
        Assert.AreEqual("?name NotEqual x", Write(((Filter)question.Where.Filters[1]).Expression));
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
    public void Parse_Exists_IsAnExpression()
    {
        Question question = SparqlParser.Parse("SELECT * { ?a <p:p> ?b FILTER EXISTS { ?a <p:q> ?c } FILTER(!EXISTS { ?a <p:r> ?d } || ?b = 1) }");

        Filter[] filters = [.. question.Where.Filters.Cast<Filter>()];
        Assert.IsInstanceOfType<ExistsExpression>(filters[0].Expression);
        Assert.IsInstanceOfType<ExistsExpression>(((NotExpression)((OrExpression)filters[1].Expression).Parts[0]).Part);
        CollectionAssert.AreEqual(new[] { "a", "b" }, question.Variables.ToArray());
    }

    [TestMethod]
    public void Parse_Minus_GivesNoVariablesToTheAnswer()
    {
        Question question = SparqlParser.Parse("SELECT * { ?a <p:p> ?b MINUS { ?a <p:q> ?c } . ?b <p:r> ?d }");

        CollectionAssert.AreEqual(new[] { typeof(Pattern), typeof(Minus), typeof(Pattern) }, question.Where.Elements.Select(element => element.GetType()).ToArray());
        CollectionAssert.AreEqual(new[] { "a", "b", "d" }, question.Variables.ToArray());
    }

    [TestMethod]
    [DataRow("SELECT * { ?a <p:p> ?b VALUES ?b { 1 UNDEF 'x'@en } }", "b", "\"1\"|-|\"x\"")]
    [DataRow("SELECT * { VALUES (?b ?c) { (1 <x:y>) (UNDEF true) } . ?a <p:p> ?b }", "b c", "\"1\" <x:y>|- \"true\"")]
    [DataRow("SELECT * { ?a <p:p> ?b VALUES (?b) { } }", "b", "")]
    public void Parse_Values_ReadsTheRows(string query, string names, string rows)
    {
        ValueList values = SparqlParser.Parse(query).Where.Elements.OfType<ValueList>().Single();

        Assert.AreEqual(names, string.Join(' ', values.Names));
        Assert.AreEqual(rows, string.Join('|', values.Rows.Select(row => string.Join(' ', row.Select(term => term?.ToString() ?? "-")))));
    }

    [TestMethod]
    public void Parse_ValuesAfterTheLastBrace_JoinsAfterTheFilters()
    {
        Question question = SparqlParser.Parse("SELECT ?a { ?a <p:p> ?b FILTER(?b > 1) } LIMIT 5 VALUES ?b { 2 }");

        Assert.IsEmpty(question.Where.Filters);
        CollectionAssert.AreEqual(new[] { typeof(Alternatives), typeof(ValueList) }, question.Where.Elements.Select(element => element.GetType()).ToArray());
        Assert.HasCount(1, ((Alternatives)question.Where.Elements[0]).Branches.Single().Filters);
    }

    [TestMethod]
    [DataRow('+')]
    [DataRow('-')]
    [DataRow('*')]
    [DataRow('/')]
    public void Parse_LongCalculation_IsRefusedInsteadOfEndingTheProcess(char sign)
    {
        Assert.Contains("at most 500 times", Assert.ThrowsExactly<QuestionException>(() => SparqlParser.Parse(Calculate(501))).Message);
        Assert.IsNotNull(SparqlParser.Parse(Calculate(500)));

        string Calculate(int count) => $"SELECT * {{ ?s <p:p> ?n FILTER(?n{string.Concat(Enumerable.Repeat($" {sign} ?n", count))} > 1) }}";
    }

    [TestMethod]
    public void Parse_HostileNesting_IsRefusedInsteadOfEndingTheProcess()
    {
        string text = "SELECT * " + new string('{', 100_000);

        Assert.Contains("nested more than 50 deep", Assert.ThrowsExactly<QuestionException>(() => SparqlParser.Parse(text)).Message);
        string signs = "SELECT * { ?s <p:p> 1 FILTER(" + string.Concat(Enumerable.Repeat("- ", 100_000));
        Assert.Contains("nested more than 50 deep", Assert.ThrowsExactly<QuestionException>(() => SparqlParser.Parse(signs)).Message);
        string brackets = "SELECT * { ?s <p:p> 1 FILTER" + new string('(', 100_000);
        Assert.Contains("nested more than 50 deep", Assert.ThrowsExactly<QuestionException>(() => SparqlParser.Parse(brackets)).Message);
    }

    [TestMethod]
    [DataRow("?a = 1 || ?a = 2 && ?a = 3", "(?a Equal 1 || (?a Equal 2 && ?a Equal 3))")]
    [DataRow("(?a = 1 || ?a = 2) && !BOUND(?a)", "((?a Equal 1 || ?a Equal 2) && !HasValue(?a))")]
    [DataRow("!(?a != 1)", "!?a NotEqual 1")]
    [DataRow("!!BOUND(?a)", "HasValue(?a)")]
    [DataRow("?a IN (1, 2)", "(?a Equal 1 || ?a Equal 2)")]
    [DataRow("?a not in ()", "!()")]
    [DataRow("LCASE(STR(?a)) = 'x'", "LowerCase(PlainText(?a)) Equal x")]
    [DataRow("lang(?a) = \"en\"", "Language(?a) Equal en")]
    [DataRow("?a + 1 * 2 - 3 = ?b / 4 / 5", "((?a + (1 * 2)) - 3) Equal ((?b / 4) / 5)")]
    [DataRow("(?a + 1) * 2 > 0", "((?a + 1) * 2) Greater 0")]
    [DataRow("?a -1 = 0", "(?a - 1) Equal 0")]
    [DataRow("?a + -5 = +5", "(?a + -5) Equal +5")]
    [DataRow("-?a - -?b < 0", "((0 - ?a) - (0 - ?b)) Less 0")]
    [DataRow("REGEX(?a, 'x y')", "Contains(?a, x y)")]
    [DataRow("REGEX(?a, '^x')", "StartsWith(?a, x)")]
    [DataRow("REGEX(?a, 'x$', 'i')", "EndsWith(LowerCase(?a), LowerCase(x))")]
    [DataRow("COALESCE(IF(?a > 1, abs(?b), ROUND(-1.5)), 0)", "FirstValue(Choose(?a Greater 1, Absolute(?b), Round(-1.5)), 0)")]
    [DataRow("SUBSTR(?a, 2) = SUBSTR(?b, 1, STRLEN(?a))", "Substring(?a, 2) Equal Substring(?b, 1, TextLength(?a))")]
    [DataRow("YEAR(?a) + MONTH(?a) + DAY(?a)", "((Year(?a) + Month(?a)) + Day(?a))")]
    [DataRow("CONTAINS(CONCAT(?a, '-', ?b), \"y\")", "Contains(Concatenate(?a, -, ?b), y)")]
    [DataRow("ceil(?a) + FLOOR(?b)", "(Ceiling(?a) + Floor(?b))")]
    [DataRow("<http://www.w3.org/2001/XMLSchema#integer>(?a) + <http://www.w3.org/2001/XMLSchema#decimal>(?b)", "(ToInteger(?a) + ToDecimal(?b))")]
    [DataRow("REPLACE(?a, 'b', 'c', '')", "Replace(?a, b, c)")]
    public void Parse_Expression_BindsItsPartsInTheStandardOrder(string text, string expected)
    {
        Question question = SparqlParser.Parse($"SELECT ?a {{ ?a <p:p> ?b BIND(({text}) AS ?c) }}");

        Assert.AreEqual(expected, Write(((Assignment)question.Where.Elements[1]).Value));
    }

    [TestMethod]
    public void Parse_ValuesWorkedOutInSelect_AreBoundAtTheEnd()
    {
        Question question = SparqlParser.Parse("SELECT ?a (?b * 2 AS ?c) (SUM(?b - 1) AS ?d) (COUNT(?a) AS ?e) { ?a <p:p> ?b }");

        CollectionAssert.AreEqual(new[] { "a", "c", "d", "e" }, question.Variables.ToArray());
        CollectionAssert.AreEqual(new[] { "(?b * 2)", "(?b - 1)" }, question.Where.Elements.OfType<Assignment>().Select(assignment => Write(assignment.Value)).ToArray());
        Assert.AreEqual(((Assignment)question.Where.Elements[2]).Variable, question.Calculations[0].Variable);
        Assert.AreEqual("a", question.Calculations[1].Variable);
    }

    [TestMethod]
    public void Parse_FunctionNameAsPrefix_IsStillAPrefix()
    {
        Question question = SparqlParser.Parse("PREFIX str: <x:> SELECT ?a { ?a str:p ?b FILTER(?b = str:q) }");

        Assert.AreEqual("?b Equal x:q", Write(((Filter)question.Where.Filters.Single()).Expression));
    }

    // SPARQL 1.1 section 18.2.2.4. The names with a space are ScOWL's own, which no question can write.
    [TestMethod]
    [DataRow("?a <p:p>/<p:q> ?b", "?a p:p ?path 1 . ?path 1 p:q ?b")]
    [DataRow("?a ^<p:p> ?b", "?b p:p ?a")]
    [DataRow("?a ^<p:p>/<p:q> ?b", "?path 1 p:p ?a . ?path 1 p:q ?b")]
    [DataRow("?a ^(<p:p>/<p:q>) ?b", "?b p:p ?path 1 . ?path 1 p:q ?a")]
    [DataRow("?a <p:p>|<p:q>/<p:r> ?b", "{ ?a p:p ?b } UNION { ?a p:q ?path 1 . ?path 1 p:r ?b }")]
    [DataRow("?a (<p:p>|<p:q>)/<p:r> ?b", "{ ?a p:p ?path 1 } UNION { ?a p:q ?path 1 } . ?path 1 p:r ?b")]
    [DataRow("?a <p:p>/<p:q> ?b, ?c", "?a p:p ?path 1 . ?path 1 p:q ?b . ?a p:p ?path 2 . ?path 2 p:q ?c")]
    [DataRow("?a <p:p>?b", "?a p:p ?b")]
    [DataRow("?a <p:p>/<p:q>?b; <p:r> ?c", "?a p:p ?path 1 . ?path 1 p:q ?b . ?a p:r ?c")]
    [DataRow("?a <p:p> +5", "?a p:p +5")]
    [DataRow("'Bell' ^<p:p> ?a", "?a p:p Bell")]
    [DataRow("12 ^<p:p> ?a", "?a p:p 12")]
    [DataRow("'Bell' ^<p:p>/<p:q> ?b", "?path 1 p:p Bell . ?path 1 p:q ?b")]
    [DataRow("'Bell' ^(<p:p>/<p:q>) ?b", "?b p:p ?path 1 . ?path 1 p:q Bell")]
    [DataRow("'Bell' ^<p:p>|^<p:q> ?a", "{ ?a p:p Bell } UNION { ?a p:q Bell }")]
    public void Parse_Path_BecomesStatements(string pattern, string expected)
    {
        Question question = SparqlParser.Parse($"SELECT * {{ {pattern} }}");

        Assert.AreEqual(expected, WritePatterns(question.Where));
    }

    [TestMethod]
    public void Parse_StarWithAPath_LeavesOutTheVariablesOfThePath()
    {
        Question question = SparqlParser.Parse("SELECT * { ?a <p:p>/<p:q>/<p:r> ?b }");

        CollectionAssert.AreEqual(new[] { "a", "b" }, question.Variables.ToArray());
    }

    [TestMethod]
    public void Parse_PathsWithTooManySteps_AreRefused()
    {
        string path = string.Join('/', Enumerable.Repeat("<p:p>", 101));

        QuestionException exception = Assert.ThrowsExactly<QuestionException>(() => SparqlParser.Parse($"SELECT ?a {{ ?a {path} ?b, ?c, ?d, ?e, ?f }}"));

        Assert.Contains("more than 500 steps", exception.Message);
    }

    [TestMethod]
    public void Parse_PathInTooManyBrackets_IsRefused()
    {
        string path = $"{new string('(', 10_000)}<p:p>{new string(')', 10_000)}";

        QuestionException exception = Assert.ThrowsExactly<QuestionException>(() => SparqlParser.Parse($"SELECT ?a {{ ?a {path} ?b }}"));

        Assert.Contains("nested more than 50 deep", exception.Message);
    }

    private static string WritePatterns(Group group) => string.Join(" . ", group.Elements.Select(element => element switch
    {
        Pattern pattern => $"{WriteTerm(pattern.Subject)} {pattern.Predicate} {WriteTerm(pattern.Object)}",
        Alternatives alternatives => string.Join(" UNION ", alternatives.Branches.Select(branch => $"{{ {WritePatterns(branch)} }}")),
        _ => throw new NotSupportedException(),
    }));

    private static string WriteTerm(QuestionTerm term) => Write(new TermExpression(term));

    private static string Write(Expression expression) => expression switch
    {
        TermExpression { Term: Variable variable } => $"?{variable.Name}",
        TermExpression { Term: Known { Term: Literal literal } } => literal.Text,
        TermExpression { Term: Known known } => ((Iri)known.Term).Value,
        ComparisonExpression comparison => $"{Write(comparison.Left)} {comparison.Operator} {Write(comparison.Right)}",
        ArithmeticExpression arithmetic => $"({Write(arithmetic.Left)} {"+-*/"[(int)arithmetic.Operator]} {Write(arithmetic.Right)})",
        AndExpression and => $"({string.Join(" && ", and.Parts.Select(Write))})",
        OrExpression or => $"({string.Join(" || ", or.Parts.Select(Write))})",
        NotExpression not => $"!{Write(not.Part)}",
        FunctionExpression function => $"{function.Function}({string.Join(", ", function.Arguments.Select(Write))})",
        _ => throw new NotSupportedException(),
    };

    [TestMethod]
    public void Parse_Star_MeansEveryVariable()
    {
        CollectionAssert.AreEqual(new[] { "a", "b" }, SparqlParser.Parse("SELECT * { ?a <p:p> ?b . ?b <p:q> ?a }").Variables.ToArray());
    }

    [TestMethod]
    public void Parse_BracesNestedAsDeepAsAllowed_AreAccepted()
    {
        string question = "SELECT ?a " + new string('{', 50) + " ?a <x:/p> ?b " + new string('}', 50);

        Assert.IsNotNull(SparqlParser.Parse(question));
    }

    [TestMethod]
    [DataRow("DELETE WHERE { ?s ?p ?o }", "ScOWL only reads")]
    [DataRow("INSERT DATA { <a:a> <b:b> 1 }", "ScOWL only reads")]
    [DataRow("ASK { ?s <p:p> 1 }", "does not support ASK")]
    [DataRow("SELECT ?s { ?s <p:p> 1 MINUS ?s <p:q> 1 }", "expected '{'")]
    [DataRow("SELECT ?s { ?s <p:p> 1 VALUES ?s { ?x } }", "not variables")]
    [DataRow("SELECT ?s { ?s <p:p> 1 VALUES (?s ?x) { (1) } }", "needs 2 in each pair of brackets, not 1")]
    [DataRow("SELECT ?s { ?s <p:p> 1 VALUES (?s ?s) { (1 1) } }", "names ?s twice")]
    [DataRow("SELECT (COUNT(?s) AS ?n) { ?s <p:p> 1 } VALUES ?n { 1 }", "Move it inside the braces")]
    [DataRow("SELECT ?s { GRAPH <g:g> { ?s <p:p> 1 } }", "does not support GRAPH")]
    [DataRow("SELECT ?s { ?s <p:p> 1 FILTER NOT (?s = 1) }", "expected EXISTS")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } GROUP BY ?s HAVING (?s > 1)", "?s is not a calculation")]
    [DataRow("SELECT ?s (COUNT(*) AS ?n) { ?s <p:p> 1 } GROUP BY ?s HAVING (?n = 2)", "before SELECT names ?n")]
    [DataRow("SELECT ?s (SUM(?o) AS ?n) { ?s <p:p> ?o } GROUP BY ?s HAVING (COUNT(*) > 1 && ?n > 2)", "before SELECT names ?n")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } GROUP BY ?s HAVING (COUNT(*) > ?s)", "only a value here")]
    [DataRow("SELECT ?s { ?s ?p 1 }", "a variable as the property")]
    [DataRow("SELECT ?s { ?s <p:p>+ ?o }", "does not support a path with + yet")]
    [DataRow("SELECT ?s { ?s <p:p>* ?o }", "does not support a path with * yet")]
    [DataRow("SELECT ?s { ?s <p:p>? ?o }", "does not support a path with ? yet")]
    [DataRow("SELECT ?s { ?s <p:p>?<o:o> }", "does not support a path with ? yet")]
    [DataRow("SELECT ?s { ?s (<p:p>?) ?o }", "does not support a path with ? yet")]
    [DataRow("SELECT ?s { ?s (<p:p>/<p:q>)+ ?o }", "does not support a path with + yet")]
    [DataRow("SELECT ?s { ?s !<p:p> ?o }", "does not support a path with ! yet")]
    [DataRow("SELECT ?s { ?s <p:p>/!(<p:q>|^<p:r>) ?o }", "does not support a path with ! yet")]
    [DataRow("SELECT ?s { ?s (<p:p>?o) ?x }", "expected ')' before ?o")]
    [DataRow("SELECT ?s { ?s <p:p>?o/<p:q> ?x }", "expected '.' or '}'")]
    [DataRow("SELECT ?s { ?s ^^<p:p> ?o }", "expected an IRI")]
    [DataRow("SELECT ?s { ?s <p:p>/ ?o }", "expected an IRI")]
    [DataRow("SELECT (COUNT(?s)) { ?s <p:p> 1 }", "expected AS")]
    [DataRow("SELECT (SUM(*) AS ?n) { ?s <p:p> 1 }", "expected a variable")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } GROUP ?s", "expected BY")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } GROUP BY 1", "expected a variable to group by")]
    [DataRow("SELECT ?s { ?s <p:p> 1 FILTER ?s = 1 }", "expected '('")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } GROUP BY ?s HAVING(COUNT(*) > 1 || COUNT(*) < 5)", "does not support || in HAVING")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER(NOT ?o) }", "expected EXISTS after NOT")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } GROUP BY ?s HAVING(EXISTS { ?s <p:q> 1 })", "does not support EXISTS in HAVING")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } GROUP BY ?s HAVING(NOT EXISTS { ?s <p:q> 1 })", "does not support EXISTS in HAVING")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } ORDER BY EXISTS { ?s <p:q> 1 }", "does not support EXISTS in ORDER BY")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } ORDER BY DESC(EXISTS { ?s <p:q> 1 })", "does not support EXISTS in ORDER BY")]
    [DataRow("SELECT (?o AS ?x) { ?s <p:p> ?o FILTER EXISTS { ?s <p:q> ?x } }", "SELECT cannot give ?x a value")]
    [DataRow("SELECT (?o AS ?x) { ?s <p:p> ?o FILTER NOT EXISTS { ?s <p:q> ?x } }", "SELECT cannot give ?x a value")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER(RAND() > ?o) }", "does not support RAND")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER(<p:f>(?o) > 1) }", "does not support the function <p:f>")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER <http://www.w3.org/2001/XMLSchema#boolean>(?o) }", "does not support the function <http://www.w3.org/2001/XMLSchema#boolean>")]
    [DataRow("SELECT ?s { ?s <p:p> ?o BIND(<http://www.w3.org/2001/XMLSchema#dateTime>(?o) AS ?d) }", "does not support the function <http://www.w3.org/2001/XMLSchema#dateTime>")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER <http://www.w3.org/2001/XMLSchema#float>(?o) }", "does not support the function <http://www.w3.org/2001/XMLSchema#float>")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER(<http://www.w3.org/2001/XMLSchema#integer>(?o, ?s) > 1) }", "xsd:integer needs 1")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER(REPLACE(?o, 'a.', 'b') = 'b') }", "only as REPLACE(?name")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER(REPLACE(?o, 'a', '$0') = 'b') }", "only as REPLACE(?name")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER(REPLACE(?o, 'a', 'b', 'i') = 'b') }", "only as REPLACE(?name")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER(REPLACE(?o, ?s, 'b') = 'b') }", "only as REPLACE(?name")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER(SUBSTR(?o) = 'a') }", "SUBSTR needs 2 or 3 in its brackets, not 1")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER(IF(?o, 1) = 1) }", "IF needs 3")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER CONTAINS(?o) }", "CONTAINS needs 2")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER(BOUND(1)) }", "BOUND needs a variable")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER(?o NOT 1) }", "expected IN after NOT")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER REGEX(?o, 'a.*b') }", "only for a plain text")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER REGEX(?o, '^a$') }", "only for a plain text")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER REGEX(?o, ?s) }", "only as REGEX(?name")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER REGEX(?o, 'a', 'x') }", "only as REGEX(?name")]
    [DataRow("SELECT ?s { ?s <p:p> ?o BIND(?o) }", "expected AS")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } GROUP BY ?s HAVING(LCASE(?s) = 'a')", "only the calculations COUNT")]
    [DataRow("SELECT (LCASE(?s)) { ?s <p:p> 1 }", "expected AS")]
    [DataRow("SELECT ?s { ?s <p:p> ?o FILTER(?o +) }", "expected")]
    [DataRow("SELECT ?s { ?s <p:p> [] }", "does not support blank nodes")]
    [DataRow("SELECT ?s { ?s <p:p> 1 . 1 <p:p> ?s }", "cannot be about a text or a number")]
    [DataRow("SELECT ?s { 'Bell' <p:p> ?s }", "cannot be about a text or a number")]
    [DataRow("SELECT ?s { 'Bell' . ?s <p:p> 1 }", "cannot be about a text or a number")]
    [DataRow("SELECT ?s { 'Bell' ^<p:p> ?s ; <p:q> ?s }", "cannot be about a text or a number")]
    [DataRow("SELECT ?s { 'Bell' ^<p:p>|<p:q> ?s }", "cannot be about a text or a number")]
    [DataRow("SELECT ?s { 'Bell' ^^<p:p> ?s }", "expected an IRI")]
    [DataRow("SELECT ?s { 'Bell' ^(^<p:p>) ?s }", "cannot be about a text or a number")]
    [DataRow("SELECT ?s { ?s <p:p> 1 ?s <p:q> 2 }", "expected '.' or '}'")]
    [DataRow("SELECT { ?s <p:p> 1 }", "expected * or a variable")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } nonsense", "expected the question to end here")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } ORDER ?s", "expected BY")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } ORDER BY 1", "expected a variable to sort by")]
    [DataRow("SELECT ?s { ?s <p:p> 1 } LIMIT 99999999999999999999", "is too large")]
    [DataRow("nonsense", "expected SELECT")]
    public void Parse_UnsupportedPart_IsNamedAndRefused(string text, string expected)
    {
        QuestionException exception = Assert.ThrowsExactly<QuestionException>(() => SparqlParser.Parse(text));

        Assert.Contains(expected, exception.Message);
        Assert.StartsWith("The question, line 1, column", exception.Message);
    }

    // Planning takes the square of the number of parts. The MCP server answers one question at a time.
    [TestMethod]
    [Timeout(10_000)]
    [DataRow("SELECT ?s { ?s <p:p> 1 ", "BIND(1 AS ?v{0}) ", "}")]
    [DataRow("SELECT ?s { ", "?s <p:p> ?v{0} . ", "}")]
    [DataRow("SELECT ?s { ?s <p:p> ?o ", "FILTER(?o != {0}) ", "}")]
    [DataRow("SELECT ?s { ?s <p:p> 1 ", "OPTIONAL {{ ?s <p:q> ?v{0} }} ", "}")]
    [DataRow("SELECT ", "(1 AS ?v{0}) ", "{ ?s <p:p> 1 }")]
    public void Parse_TensOfThousandsOfParts_IsRefused(string start, string part, string end)
    {
        string question = start + string.Concat(Enumerable.Range(0, 50_000).Select(number => string.Format(CultureInfo.InvariantCulture, part, number))) + end;

        QuestionException exception = Assert.ThrowsExactly<QuestionException>(() => SparqlParser.Parse(question));

        Assert.Contains("more than 2000 statements", exception.Message);
    }
}

