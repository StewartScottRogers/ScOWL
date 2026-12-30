namespace ScOWL.Databases.Firebird;

[TestClass]
public static class TestSetup
{
    [AssemblyInitialize]
    public static void Create(TestContext context) => TestDatabase.Create();

    [AssemblyCleanup]
    public static void Drop() => TestDatabase.Drop();
}
