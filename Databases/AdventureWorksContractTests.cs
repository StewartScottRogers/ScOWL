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
        Assert.StartsWith("11 of 11 linked columns", _output.ToString());
    }

    [TestMethod]
    public void Ask_WhoOrderedForMoreThan100_FindsPeopleAndStores()
    {
        string[] answers = Ask("SELECT ?name ?total WHERE { ?order aw:placedBy ?c ; aw:total ?total . ?c aw:buyer ?b . ?b aw:name ?name FILTER(?total > 100) } ORDER BY DESC(?total) ?name");

        CollectionAssert.AreEqual(new[] { "name,total", "Bike World,900", "Bike World,120.5", "\"O'Brien, Jr\",120.5" }, answers);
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
