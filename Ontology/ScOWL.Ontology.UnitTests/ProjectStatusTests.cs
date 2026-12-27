namespace ScOWL.Ontology;

[TestClass]
public sealed class ProjectStatusTests
{
    [TestMethod]
    public void Message_SaysNothingIsImplementedYet()
    {
        Assert.AreEqual("ScOWL is a starter project. Nothing is implemented yet.", ProjectStatus.Message);
    }
}
