using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Network;

namespace ScOWL.Databases.PostgreSql;

[TestClass]
public sealed class ConnectionSettingsTests
{
    [TestMethod]
    [DataRow("Host=db;Port=6000;Database=shop;Username=me;Password='a;b';SSL Mode=VerifyFull")]
    [DataRow("server=db;port=6000;dbname=shop;user id=me;password=\"a;b\";sslmode=verify-full")]
    [DataRow("postgresql://me:a%3Bb@db:6000/shop?sslmode=verify-full")]
    public void Parse_EveryForm_GivesTheSameSettings(string text)
    {
        Assert.AreEqual(new ConnectionSettings("db", 6000, "shop", "me", "a;b", Encryption.VerifyFull), PostgreSqlProvider.ReadSettings(text));
    }

    [TestMethod]
    [DataRow("Username=me")]
    [DataRow("postgres://me@localhost")]
    public void Parse_OnlyAUser_TakesTheUsualValues(string text)
    {
        Assert.AreEqual(new ConnectionSettings("localhost", 5432, "me", "me", null, Encryption.Prefer), PostgreSqlProvider.ReadSettings(text));
    }

    [TestMethod]
    [DataRow("Host=db;Password=hunter2", "names no user")]
    [DataRow("Username=me;Password=hunter2;Pooling=true", "does not know the PostgreSQL setting 'pooling'")]
    [DataRow("Username=me;Password=hunter2;SslMode=verify-ca", "does not know this SslMode")]
    [DataRow("Username=me;Password=hunter2;Port=70000", "port is not a number")]
    [DataRow("host=db user=me password=hunter2", "Put a semicolon")]
    [DataRow("hunter2", "is not in the form")]
    [DataRow("postgresql://me:hunter2@db:port/x", "is not in the form")]
    public void Parse_Problem_IsNamedWithoutThePassword(string text, string expected)
    {
        DatabaseException exception = Assert.ThrowsExactly<DatabaseException>(() => PostgreSqlProvider.ReadSettings(text));

        Assert.Contains(expected, exception.Message);
        Assert.DoesNotContain("hunter2", exception.ToString());
    }

    [TestMethod]
    public void ToString_NeverShowsThePassword()
    {
        Assert.DoesNotContain("hunter2", PostgreSqlProvider.ReadSettings("Username=me;Password=hunter2").ToString());
    }
}
