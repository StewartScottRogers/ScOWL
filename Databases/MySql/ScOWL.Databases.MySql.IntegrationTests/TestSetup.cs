namespace ScOWL.Databases.MySql;

[TestClass]
public static class TestSetup
{
    [AssemblyInitialize]
    public static void Create(TestContext context)
    {
        TestDatabase.OnMySql.Create();
        TestDatabase.OnMariaDb.Create();
    }

    [AssemblyCleanup]
    public static void Drop()
    {
        TestDatabase.OnMySql.Drop();
        TestDatabase.OnMariaDb.Drop();
    }
}
