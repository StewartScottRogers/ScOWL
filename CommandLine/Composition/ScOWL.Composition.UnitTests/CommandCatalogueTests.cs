using ScOWL.Command.Abstractions;

namespace ScOWL.Composition;

[TestClass]
public sealed class CommandCatalogueTests
{
    [TestMethod]
    public void All_CommandNames_AreUnique()
    {
        string[] names = CommandCatalogue.All.Select(command => command.Name).ToArray();

        Assert.Contains("status", names);
        Assert.AreEqual(names.Length, names.Distinct().Count());
    }

    [TestMethod]
    public void All_Commands_HaveASummaryForTheHelp()
    {
        foreach (IScOWLCommand command in CommandCatalogue.All)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(command.Summary), $"'{command.Name}' has no summary.");
        }
    }
}
