using System.Security.Cryptography;
using System.Text;

namespace ScOWL.Databases.MySql;

/// <summary>Proves to the server that the user knows the password, without sending it.</summary>
internal static class PasswordProof
{
    internal const string Sha2 = "caching_sha2_password";
    internal const string Native = "mysql_native_password";

    /// <summary>Works out the proof for a kind of sign-in, or gives null when ScOWL does not know that kind.</summary>
    /// <param name="kind">The kind, as the server names it.</param>
    /// <param name="password">The password.</param>
    /// <param name="challenge">What the server made up for this connection.</param>
    internal static byte[]? Create(string kind, string password, byte[] challenge)
    {
        byte[] secret = Encoding.UTF8.GetBytes(password);
        return kind switch
        {
            Sha2 or Native when secret.Length == 0 => [],
            Sha2 => ProveWithSha256(secret, challenge),
            Native => ProveWithSha1(secret, challenge),
            _ => null,
        };
    }

    /// <summary>Hides the password so that only the server can read it, for a connection that is not encrypted.</summary>
    internal static byte[] Encrypt(string password, byte[] challenge, string publicKey)
    {
        using RSA key = RSA.Create();
        key.ImportFromPem(publicKey);
        byte[] ended = [.. Encoding.UTF8.GetBytes(password), 0];
        return key.Encrypt([.. ended.Select((letter, index) => (byte)(letter ^ challenge[index % challenge.Length]))], RSAEncryptionPadding.OaepSHA1);
    }

    private static byte[] ProveWithSha256(byte[] secret, byte[] challenge)
    {
        byte[] once = SHA256.HashData(secret);
        return Mix(once, SHA256.HashData([.. SHA256.HashData(once), .. challenge]));
    }

    // This is how MySQL signed in before version 8, and some users still have it. Nobody can choose another hash here.
    private static byte[] ProveWithSha1(byte[] secret, byte[] challenge)
    {
        byte[] once = SHA1.HashData(secret);
        return Mix(once, SHA1.HashData([.. challenge, .. SHA1.HashData(once)]));
    }

    private static byte[] Mix(byte[] first, byte[] second) => [.. first.Zip(second, (left, right) => (byte)(left ^ right))];
}
