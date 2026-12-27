using System.Data.Common;
using System.Globalization;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.PostgreSql;

/// <summary>What it takes to connect. Its errors name settings, and never repeat their values.</summary>
internal sealed record ConnectionSettings(string Host, int Port, string Database, string User, string? Password, Encryption Encryption)
{
    private const string UsualPort = "5432";

    // .NET programs and PostgreSQL's own programs name the same settings differently.
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["host"] = "host",
        ["server"] = "host",
        ["port"] = "port",
        ["database"] = "database",
        ["dbname"] = "database",
        ["user"] = "user",
        ["username"] = "user",
        ["user id"] = "user",
        ["password"] = "password",
        ["sslmode"] = "sslmode",
        ["ssl mode"] = "sslmode",
    };

    /// <summary>Reads <c>Host=…;Database=…;Username=…;Password=…</c> or <c>postgresql://user:password@host/database</c>.</summary>
    internal static ConnectionSettings Parse(string connectionInformation)
    {
        bool isAddress = connectionInformation.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)
            || connectionInformation.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase);
        Dictionary<string, string> settings = isAddress ? ReadAddress(connectionInformation) : ReadPairs(connectionInformation);

        string host = settings.GetValueOrDefault("host", "localhost");
        if (host.Any(char.IsWhiteSpace))
        {
            throw new DatabaseException("The host has a space in it. Put a semicolon between the settings, as in Host=myserver;Database=mydatabase;Username=me.");
        }

        if (!settings.TryGetValue("user", out string? user))
        {
            throw new DatabaseException("The connection information names no user. Add Username=.");
        }

        if (!int.TryParse(settings.GetValueOrDefault("port", UsualPort), NumberStyles.None, CultureInfo.InvariantCulture, out int port) || port is 0 or > ushort.MaxValue)
        {
            throw new DatabaseException("The port is not a number from 1 to 65535.");
        }

        return new ConnectionSettings(
            host,
            port,
            settings.GetValueOrDefault("database", user),
            user,
            settings.GetValueOrDefault("password"),
            ReadEncryption(settings.GetValueOrDefault("sslmode", "prefer")));
    }

    private static Dictionary<string, string> ReadPairs(string text)
    {
        DbConnectionStringBuilder builder = [];
        try
        {
            builder.ConnectionString = text;
        }
        catch (ArgumentException)
        {
            // The exception repeats part of the text, so it goes no further.
            throw new DatabaseException("The connection information is not in the form Host=myserver;Database=mydatabase;Username=me;Password=secret.");
        }

        Dictionary<string, string> settings = [];
        foreach (string key in builder.Keys)
        {
            Add(settings, key, (string)builder[key]);
        }

        return settings;
    }

    private static Dictionary<string, string> ReadAddress(string text)
    {
        if (!Uri.TryCreate(text, UriKind.Absolute, out Uri? address))
        {
            throw new DatabaseException("The connection information is not in the form postgresql://user:password@host:5432/database.");
        }

        Dictionary<string, string> settings = [];
        string[] userAndPassword = address.UserInfo.Split(':', 2);
        AddIfPresent(settings, "host", address.IdnHost);
        AddIfPresent(settings, "port", address.Port > 0 ? address.Port.ToString(CultureInfo.InvariantCulture) : string.Empty);
        AddIfPresent(settings, "database", Uri.UnescapeDataString(address.AbsolutePath.TrimStart('/')));
        AddIfPresent(settings, "user", Uri.UnescapeDataString(userAndPassword[0]));
        AddIfPresent(settings, "password", Uri.UnescapeDataString(userAndPassword.ElementAtOrDefault(1) ?? string.Empty));
        foreach (string pair in address.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] nameAndValue = pair.Split('=', 2);
            Add(settings, Uri.UnescapeDataString(nameAndValue[0]), Uri.UnescapeDataString(nameAndValue.ElementAtOrDefault(1) ?? string.Empty));
        }

        return settings;
    }

    private static void AddIfPresent(Dictionary<string, string> settings, string name, string value)
    {
        if (value.Length > 0)
        {
            Add(settings, name, value);
        }
    }

    private static void Add(Dictionary<string, string> settings, string name, string value)
    {
        settings[Names.TryGetValue(name, out string? known) ? known : throw new DatabaseException($"ScOWL does not know the PostgreSQL setting '{name}'. It knows Host, Port, Database, Username, Password and SslMode.")] = value;
    }

    private static Encryption ReadEncryption(string mode) => mode.Replace("-", string.Empty, StringComparison.Ordinal).ToUpperInvariant() switch
    {
        "DISABLE" => Encryption.Disable,
        "PREFER" => Encryption.Prefer,
        "REQUIRE" => Encryption.Require,
        "VERIFYFULL" => Encryption.VerifyFull,
        _ => throw new DatabaseException("ScOWL does not know this SslMode. It knows disable, prefer, require and verify-full."),
    };

    // A record writes out all it holds, and this one holds a password.
    public override string ToString() => nameof(ConnectionSettings);
}
