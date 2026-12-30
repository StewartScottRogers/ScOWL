using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.MySql;

[TestClass]
public sealed class MySqlProviderTests : ServerContractTests
{
    protected override IDatabaseProvider Provider { get; } = new MySqlProvider();

    private protected override TestDatabase Database => TestDatabase.OnMySql;

    // The server remembers a user who signed in once, and then asks for less. Without that memory it wants the password itself.
    [TestMethod]
    [DataRow("caching_sha2_password", "disable")]
    [DataRow("caching_sha2_password", "require")]
    public void Open_UserThatTheServerDoesNotRemember_SignsIn(string kind, string mode)
    {
        string user = $"scowl_{Guid.NewGuid():N}"[..20];
        using MySqlConnection owner = Database.Open(isReadOnly: false);
        Run(owner, $"CREATE USER '{user}'@'%' IDENTIFIED WITH {kind} BY 'pässword 1'");
        try
        {
            using IDatabaseSession session = Provider.Open($"{ConnectionInformation};Database=information_schema;Username={user};Password=pässword 1;SslMode={mode}");
        }
        finally
        {
            Run(owner, $"DROP USER '{user}'@'%'");
        }
    }

    [TestMethod]
    public void Open_AsMariaDb_NamesTheRightKind()
    {
        Assert.Contains("--database mysql", Assert.ThrowsExactly<DatabaseException>(() => new MariaDbProvider().Open(ConnectionInformation)).Message);
    }
}
