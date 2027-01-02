using ScOWL.Command.Abstractions;
using ScOWL.Commands;
using ScOWL.Databases.Abstractions;
using ScOWL.Formats.Turtle;

namespace ScOWL.Databases;

/// <summary>
/// The whole way, from the sample's three ontology files to answers from a real database. A provider's tests link this
/// file and add a class that derives from it, and create the sample's four tables with the same rows.
/// </summary>
public abstract class AdventureWorksContractTests
{
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    /// <summary>Gets the provider.</summary>
    protected abstract IDatabaseProvider Provider { get; }

    /// <summary>Gets what it needs to connect to the test database.</summary>
    protected abstract string ConnectionInformation { get; }

    [TestMethod]
    public void Check_Sample_FindsEveryColumn()
    {
        int exitCode = Run(new CheckCommand([new TurtleReader()], new DiskFileSource(), [Provider], _ => null));

        Assert.AreEqual(ScOWLExitCodes.Success, exitCode, _error.ToString());
        Assert.StartsWith("12 of 12 linked columns", _output.ToString());
    }

    [TestMethod]
    public void Ask_WhoOrderedForMoreThan100_FindsPeopleAndStores()
    {
        string[] answers = Ask("SELECT ?name ?total WHERE { ?order aw:placedBy ?c ; aw:total ?total . ?c aw:buyer ?b . ?b aw:name ?name FILTER(?total > 100) } ORDER BY DESC(?total) ?name");

        CollectionAssert.AreEqual(new[] { "name,total", "Bike World,900", "Bike World,120.5", "\"O'Brien, Jr\",120.5" }, answers);
    }

    // Customer 102 has both a store and a contact person. This is the README's question.
    [TestMethod]
    public void Ask_WhoOrdered_AnswersEachOrderOnceWithTheStoreOrThePersonsName()
    {
        string[] answers = Ask("SELECT ?name ?total WHERE { ?order aw:placedBy ?c ; aw:total ?total . OPTIONAL { ?c aw:store ?s . ?s aw:name ?storeName } OPTIONAL { ?c aw:person ?p . ?p aw:firstName ?first ; aw:lastName ?last } BIND(COALESCE(?storeName, CONCAT(?first, \" \", ?last)) AS ?name) } ORDER BY DESC(?total) ?name");

        CollectionAssert.AreEqual(new[] { "name,total", "Bike World,900", "Bike World,120.5", "Jürgen Müller,50.25" }, answers);
    }

    [TestMethod]
    public void Ask_MoreGeneralClass_FindsEveryKind()
    {
        Assert.HasCount(4, Ask("SELECT ?p WHERE { ?p a aw:Party }"));
        Assert.HasCount(3, Ask("SELECT ?p WHERE { ?p a aw:Person }"));
    }

    [TestMethod]
    public void Ask_RevenueForEachBuyer_AddsUpTheirOrders()
    {
        string[] answers = Ask("SELECT ?name (COUNT(?o) AS ?orders) (SUM(?total) AS ?revenue) WHERE { ?o aw:placedBy ?c ; aw:total ?total . ?c aw:buyer ?b . ?b aw:name ?name } GROUP BY ?name ORDER BY DESC(?revenue) LIMIT 2");

        CollectionAssert.AreEqual(new[] { "name,orders,revenue", "Bike World,2,1020.5", "\"O'Brien, Jr\",1,120.5" }, answers);
    }

    [TestMethod]
    public void Ask_WhoOrderedForMoreThanTheAverageBuyer_ComparesWithATotalOfTotals()
    {
        const string Totals = "?o aw:placedBy ?c ; aw:total ?total . ?c aw:buyer ?b";

        string[] answers = Ask($"SELECT ?name ?spent WHERE {{ {{ SELECT ?b (SUM(?total) AS ?spent) WHERE {{ {Totals} }} GROUP BY ?b }} {{ SELECT (AVG(?each) AS ?average) WHERE {{ {{ SELECT ?b (SUM(?total) AS ?each) WHERE {{ {Totals} }} GROUP BY ?b }} }} }} ?b aw:name ?name FILTER(?spent > ?average) }}");

        CollectionAssert.AreEqual(new[] { "name,spent", "Bike World,1020.5" }, answers);
    }

    [TestMethod]
    public void Ask_HowManyParties_CountsAcrossTables()
    {
        CollectionAssert.AreEqual(new[] { "n", "3" }, Ask("SELECT (COUNT(*) AS ?n) WHERE { ?p a aw:Party }"));
    }

    [TestMethod]
    public void Ask_AboutOneThing_UsesItsIri()
    {
        string[] answers = Ask("SELECT ?name WHERE { <http://example.com/adventureworks/customer/100> aw:buyer ?b . ?b aw:lastName ?name }");

        CollectionAssert.AreEqual(new[] { "name", "Müller" }, answers);
    }

    [TestMethod]
    public void Ask_EitherOr_FindsBothKindsOfOrders()
    {
        string[] answers = Ask("SELECT ?total WHERE { ?order aw:placedBy ?c ; aw:total ?total FILTER(?total < 100 || ?total > 500) } ORDER BY ?total");

        CollectionAssert.AreEqual(new[] { "total", "50.25", "900" }, answers);
    }

    [TestMethod]
    [DataRow("CONTAINS(LCASE(?name), \"bike\")", "Bike World")]
    [DataRow("STRSTARTS(?name, \"M\")", "Müller")]
    [DataRow("STRENDS(UCASE(?name), \"ÜLLER\")", "Müller")]
    [DataRow("REGEX(?name, \"^BIKE\", \"i\")", "Bike World")]
    [DataRow("CONTAINS(?name, \"bike\")", null)]
    [DataRow("!CONTAINS(?name, \"i\") && ?name NOT IN (\"Nobody\")", "Müller")]
    public void Ask_AboutPartOfAName_FindsTheRightParties(string condition, string? expected)
    {
        string[] answers = Ask($"SELECT ?name WHERE {{ ?party aw:name ?name FILTER({condition}) }}");

        CollectionAssert.AreEqual(expected is null ? ["name"] : new[] { "name", expected }, answers);
    }

    [TestMethod]
    public void Ask_NewValuesFromBind_AreAnsweredGroupedAndSorted()
    {
        string[] labels = Ask("SELECT ?label WHERE { { ?p a aw:Person BIND(\"person\" AS ?kind) } UNION { ?p a aw:Store BIND(\"store\" AS ?kind) } ?p aw:name ?name BIND(CONCAT(UCASE(?name), \" is a \", ?kind) AS ?label) } ORDER BY ?label");
        string[] counts = Ask("SELECT ?kind (COUNT(?p) AS ?n) WHERE { { ?p a aw:Person BIND(\"person\" AS ?kind) } UNION { ?p a aw:Store BIND(\"store\" AS ?kind) } } GROUP BY ?kind ORDER BY DESC(?kind)");

        CollectionAssert.AreEquivalent(new[] { "label", "BIKE WORLD is a store", "MÜLLER is a person", "\"O'BRIEN, JR is a person\"" }, labels);
        CollectionAssert.AreEqual(new[] { "kind,n", "store,1", "person,2" }, counts);
    }

    // SQL Server keeps these totals as money, which rounds every result to four digits when nobody stops it.
    [TestMethod]
    public void Ask_Arithmetic_IsExact()
    {
        string[] taxes = Ask("SELECT ?total (?total * 0.0001 AS ?tax) WHERE { ?o aw:total ?total FILTER(?total - 0.5 < 121) } ORDER BY ?tax");
        string[] sums = Ask("SELECT (SUM(?total * 2 + 1) AS ?sum) (COUNT(?total / (?total - 900)) AS ?n) WHERE { ?o aw:total ?total }");

        CollectionAssert.AreEqual(new[] { "total,tax", "50.25,0.005025", "120.5,0.01205" }, taxes);
        CollectionAssert.AreEqual(new[] { "sum,n", "2144.5,2" }, sums);
    }

    private string[] Ask(string query)
    {
        _output.GetStringBuilder().Clear();
        AskCommand command = new([new TurtleReader()], new DiskFileSource(), [Provider], _ => null);

        int exitCode = Run(command, "--query", "PREFIX aw: <http://example.com/adventureworks/> " + query);

        Assert.AreEqual(ScOWLExitCodes.Success, exitCode, _error.ToString());
        return _output.ToString().Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
    }

    private int Run(IScOWLCommand command, params string[] others)
    {
        string samples = Path.Combine(AppContext.BaseDirectory, "AdventureWorks");
        string[] arguments = ["--ontology", samples, "--database", Provider.Name, "--connection", ConnectionInformation, .. others];
        return command.Run(new ScOWLInvocation(arguments, TextReader.Null, _output, _error, CancellationToken.None));
    }
}
