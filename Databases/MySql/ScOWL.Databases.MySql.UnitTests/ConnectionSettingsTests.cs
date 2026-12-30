using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Network;

namespace ScOWL.Databases.MySql;

[TestClass]
public sealed class ConnectionSettingsTests
{
    [TestMethod]
    [DataRow("Host=db;Port=6000;Database=shop;Username=me;Password='a;b';SslMode=verify-full")]
    [DataRow("Server=db;Port=6000;Database=shop;Uid=me;Pwd=\"a;b\";SslMode=VerifyFull")]
    [DataRow("mysql://me:a%3Bb@db:6000/shop?sslmode=verify-full")]
    public void ReadSettings_EveryForm_GivesTheSameSettings(string text)
    {
        Assert.AreEqual(new ConnectionSettings("db", 6000, "shop", "me", "a;b", Encryption.VerifyFull), MySqlProvider.ReadSettings(text));
    }

    [TestMethod]
    public void ReadSettings_OnlyWhatIsNeeded_TakesTheUsualValues()
    {
        Assert.AreEqual(new ConnectionSettings("localhost", 3306, "shop", "me", null, Encryption.Prefer), MySqlProvider.ReadSettings("Username=me;Database=shop"));
    }

    [TestMethod]
    [DataRow("Username=me;Password=hunter2", "names no database")]
    [DataRow("Username=me;Password=hunter2;Database=shop;Pooling=true", "does not know the MySQL setting 'pooling'")]
    [DataRow("postgresql://me:hunter2@db/shop", "is not in the form")]
    public void ReadSettings_Problem_IsNamedWithoutThePassword(string text, string expected)
    {
        DatabaseException exception = Assert.ThrowsExactly<DatabaseException>(() => MySqlProvider.ReadSettings(text));

        Assert.Contains(expected, exception.Message);
        Assert.DoesNotContain("hunter2", exception.ToString());
    }
}
