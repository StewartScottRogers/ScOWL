namespace ScOWL.Ontology;

[TestClass]
public sealed class ProjectStatusTests
{
    [TestMethod]
    public void Message_SaysWhatWorks()
    {
        Assert.Contains("read-only", ProjectStatus.Message);
    }
}
