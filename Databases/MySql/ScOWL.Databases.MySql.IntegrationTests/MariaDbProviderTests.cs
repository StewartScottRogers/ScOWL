using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.MySql;

[TestClass]
public sealed class MariaDbProviderTests : ServerContractTests
{
    protected override IDatabaseProvider Provider { get; } = new MariaDbProvider();

    private protected override TestDatabase Database => TestDatabase.OnMariaDb;

    [TestMethod]
    [DataRow("disable")]
    [DataRow("require")]
    public void Open_UserWithAPassword_SignsIn(string mode)
    {
        string user = $"scowl_{Guid.NewGuid():N}"[..20];
        using MySqlConnection owner = Database.Open(isReadOnly: false);
        Run(owner, $"CREATE USER '{user}'@'%' IDENTIFIED BY 'pässword 1'");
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
    public void Open_AsMySql_NamesTheRightKind()
    {
        Assert.Contains("--database mariadb", Assert.ThrowsExactly<DatabaseException>(() => new MySqlProvider().Open(ConnectionInformation)).Message);
    }
}
