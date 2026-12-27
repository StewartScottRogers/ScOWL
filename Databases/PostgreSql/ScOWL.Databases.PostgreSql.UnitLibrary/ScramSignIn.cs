using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.PostgreSql;

/// <summary>
/// Signs in with SCRAM-SHA-256 (RFC 5802 and RFC 7677). Each side proves that it knows the password, and neither sends it.
/// </summary>
internal sealed class ScramSignIn(string password, string user, string nonce)
{
    internal const string Name = "SCRAM-SHA-256";

    // "No channel binding", as the first message writes it and as the last one repeats it.
    private const string Header = "n,,";
    private const string HeaderInBase64 = "biws";

    // PostgreSQL uses 4 096 rounds unless told otherwise. A hostile server could ask for so many that ScOWL hangs.
    private const int MostRounds = 10_000_000;

    private byte[]? _expectedServerSignature;

    /// <summary>Starts a sign-in. PostgreSQL ignores the user name in it, because it already knows who connects.</summary>
    internal static ScramSignIn Create(string password) => new(password, string.Empty, Convert.ToBase64String(RandomNumberGenerator.GetBytes(18)));

    /// <summary>Gets whether the server has proved that it knows the password too.</summary>
    internal bool IsServerProved { get; private set; }

    internal string FirstMessage => Header + FirstMessageWithoutHeader;

    private string FirstMessageWithoutHeader => $"n={user},r={nonce}";

    internal string Answer(string challenge)
    {
        string serverNonce = ReadPart(challenge, "r=");
        byte[] salt = ReadBase64(challenge, "s=");
        bool hasRounds = int.TryParse(ReadPart(challenge, "i="), NumberStyles.None, CultureInfo.InvariantCulture, out int rounds);
        bool isForThisSignIn = serverNonce.StartsWith(nonce, StringComparison.Ordinal) && serverNonce.Length > nonce.Length;
        if (!isForThisSignIn || !hasRounds || rounds is < 1 or > MostRounds)
        {
            throw NotUnderstood();
        }

        byte[] saltedPassword = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password.Normalize(NormalizationForm.FormKC)), salt, rounds, HashAlgorithmName.SHA256, SHA256.HashSizeInBytes);
        string withoutProof = $"c={HeaderInBase64},r={serverNonce}";
        byte[] signed = Encoding.UTF8.GetBytes($"{FirstMessageWithoutHeader},{challenge},{withoutProof}");

        byte[] clientKey = HMACSHA256.HashData(saltedPassword, "Client Key"u8);
        byte[] clientSignature = HMACSHA256.HashData(SHA256.HashData(clientKey), signed);
        byte[] proof = [.. clientKey.Zip(clientSignature, (first, second) => (byte)(first ^ second))];
        _expectedServerSignature = HMACSHA256.HashData(HMACSHA256.HashData(saltedPassword, "Server Key"u8), signed);
        return $"{withoutProof},p={Convert.ToBase64String(proof)}";
    }

    internal void CheckServer(string lastMessage)
    {
        IsServerProved = _expectedServerSignature is not null
            && CryptographicOperations.FixedTimeEquals(_expectedServerSignature, ReadBase64(lastMessage, "v="));
        if (!IsServerProved)
        {
            throw new DatabaseException("The server does not know the password itself, so it is not the server it claims to be.");
        }
    }

    private static string ReadPart(string message, string name) =>
        message.Split(',').FirstOrDefault(part => part.StartsWith(name, StringComparison.Ordinal))?[name.Length..] ?? throw NotUnderstood();

    private static byte[] ReadBase64(string message, string name)
    {
        try
        {
            return Convert.FromBase64String(ReadPart(message, name));
        }
        catch (FormatException)
        {
            throw NotUnderstood();
        }
    }

    private static DatabaseException NotUnderstood() => new("The server's part of the sign-in makes no sense.");
}
