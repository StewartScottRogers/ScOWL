using System.Security.Cryptography;
using System.Text;

namespace ScOWL.Databases.MySql;

[TestClass]
public sealed class PasswordProofTests
{
    private static readonly byte[] Challenge = [.. Enumerable.Range(1, 20).Select(number => (byte)number)];

    [TestMethod]
    public void Create_NoPasswordOrUnknownKind_HasNoProof()
    {
        Assert.IsEmpty(PasswordProof.Create(PasswordProof.Sha2, string.Empty, Challenge)!);
        Assert.IsNull(PasswordProof.Create("mysql_clear_password", "secret", Challenge));
    }

    [TestMethod]
    public void Encrypt_Password_ComesOutOnTheServer()
    {
        using RSA key = RSA.Create(2048);

        byte[] hidden = key.Decrypt(PasswordProof.Encrypt("pässword", Challenge, key.ExportSubjectPublicKeyInfoPem()), RSAEncryptionPadding.OaepSHA1);

        Assert.AreEqual("pässword\0", Encoding.UTF8.GetString([.. hidden.Select((letter, index) => (byte)(letter ^ Challenge[index % Challenge.Length]))]));
    }
}
