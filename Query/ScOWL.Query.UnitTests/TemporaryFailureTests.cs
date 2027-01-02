namespace ScOWL.Query.UnitTests;

[TestClass]
public sealed class TemporaryFailureTests
{
    [TestMethod]
    public void Temporary_FailsOnPurpose() => Assert.Fail("BL-080: checking that a failed run is printed.");
}
