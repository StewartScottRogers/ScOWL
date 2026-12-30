using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Firebird;

/// <summary>
/// Signs in with SRP, the Secure Remote Password protocol, in Firebird's own form of it. The password is never sent, and
/// both sides end up with the same secret key, which only a server that knows the user can have. Nobody can choose another hash
/// than SHA-1 for that key.
/// </summary>
internal sealed class SrpSignIn
{
    /// <summary>The kinds that ScOWL can use, the best first. They differ only in how the proof is made.</summary>
    internal const string Kinds = "Srp512,Srp384,Srp256,Srp";

    private const int SecretLength = 32;

    // The numbers that every Firebird server and client has in common.
    private static readonly BigInteger Prime = ReadHex(
        "E67D2E994B2F900C3F41F08F5BB2627ED0D49EE1FE767A52EFCD565CD6E768812C3E1E9CE8F0A8BEA6CB13CD29DDEBF7A96D4A93B55D488DF099A15C89DCB0640738EB2CBDD9A8F7BAB561AB1B0DC1C6CDABF303264A08D1BCA932D1F1EE428B619D970F342ABA9A65793B8B2F041AE5364350C16F735F56ECBCA87BD57B29E7");

    private static readonly BigInteger Generator = 2;

    private readonly byte[] _user;
    private readonly byte[] _password;
    private readonly BigInteger _secret;
    private readonly BigInteger _public;

    internal SrpSignIn(string user, string password, ReadOnlySpan<byte> secret)
    {
        _user = Encoding.UTF8.GetBytes(user);
        _password = Encoding.UTF8.GetBytes(password);
        _secret = ToNumber(secret);
        _public = BigInteger.ModPow(Generator, _secret, Prime);
    }

    /// <summary>Gets the number that starts the sign-in, as Firebird writes it.</summary>
    internal string PublicKey => Convert.ToHexString(ToBytes(_public));

    internal static SrpSignIn Create(string user, string password) => new(user, password, RandomNumberGenerator.GetBytes(SecretLength));

    /// <summary>Answers the server's challenge.</summary>
    /// <param name="kind">One of <see cref="Kinds"/>, as the server chose.</param>
    /// <param name="challenge">The salt and the server's own public number, each after its length.</param>
    /// <returns>The proof to send, and the key that both sides now have.</returns>
    internal (string Proof, byte[] Key) Answer(string kind, ReadOnlySpan<byte> challenge)
    {
        ReadOnlySpan<byte> salt = ReadPart(ref challenge);
        string serverText = Encoding.ASCII.GetString(ReadPart(ref challenge));
        if (!BigInteger.TryParse("0" + serverText, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out BigInteger server) || (server % Prime).IsZero)
        {
            throw NotUnderstood();
        }

        BigInteger multiplier = ToNumber(SHA1.HashData([.. ToBytes(Prime), .. new byte[ToBytes(Prime).Length - 1], .. ToBytes(Generator)]));
        BigInteger scramble = ToNumber(SHA1.HashData([.. ToBytes(_public), .. ToBytes(server)]));
        BigInteger password = ToNumber(SHA1.HashData([.. salt, .. SHA1.HashData([.. _user, .. ":"u8, .. _password])]));

        // In .NET, the remainder of a number below zero is below zero too.
        BigInteger shared = (server - (multiplier * BigInteger.ModPow(Generator, password, Prime) % Prime)) % Prime;
        shared = shared.Sign < 0 ? shared + Prime : shared;
        byte[] key = SHA1.HashData(ToBytes(BigInteger.ModPow(shared, (_secret + (scramble * password)) % Prime, Prime)));

        BigInteger group = BigInteger.ModPow(ToNumber(SHA1.HashData(ToBytes(Prime))), ToNumber(SHA1.HashData(ToBytes(Generator))), Prime);
        byte[] signed = [.. ToBytes(group), .. SHA1.HashData(_user), .. salt, .. ToBytes(_public), .. ToBytes(server), .. key];
        return (Convert.ToHexString(CryptographicOperations.HashData(FindHash(kind), signed)), key);
    }

    private static HashAlgorithmName FindHash(string kind) => kind switch
    {
        "Srp" => HashAlgorithmName.SHA1,
        "Srp256" => HashAlgorithmName.SHA256,
        "Srp384" => HashAlgorithmName.SHA384,
        "Srp512" => HashAlgorithmName.SHA512,
        _ => throw new DatabaseException("The server wants a way to sign in that ScOWL does not have. It has Firebird's Srp ones."),
    };

    private static ReadOnlySpan<byte> ReadPart(ref ReadOnlySpan<byte> challenge)
    {
        if (challenge.Length < sizeof(ushort) || challenge.Length < sizeof(ushort) + BitConverter.ToUInt16(challenge))
        {
            throw NotUnderstood();
        }

        int length = BitConverter.ToUInt16(challenge);
        ReadOnlySpan<byte> part = challenge.Slice(sizeof(ushort), length);
        challenge = challenge[(sizeof(ushort) + length)..];
        return part;
    }

    private static BigInteger ReadHex(string text) => BigInteger.Parse("0" + text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);

    private static BigInteger ToNumber(ReadOnlySpan<byte> bytes) => new(bytes, isUnsigned: true, isBigEndian: true);

    private static byte[] ToBytes(BigInteger number) => number.ToByteArray(isUnsigned: true, isBigEndian: true);

    private static DatabaseException NotUnderstood() => new("The server's part of the sign-in makes no sense.");
}
