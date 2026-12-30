using System.Globalization;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Firebird;

/// <summary>Reads what went wrong. Firebird sends numbers and leaves the words to its own programs.</summary>
internal static class ServerErrors
{
    private const int End = 0;
    private const int Code = 1;
    private const int Number = 4;
    private const int Warning = 18;

    // These say only that the next one is about SQL.
    private static readonly HashSet<int> Introductions = [335544321, 335544351, 335544382, 335544436, 335544569, 336397208];

    private static readonly Dictionary<int, string> Sentences = new()
    {
        [335544334] = "A text cannot be read as the type beside it",
        [335544344] = "The server cannot open the file of the database",
        [335544352] = "This user may not do that",
        [335544361] = "The connection is read-only",
        [335544375] = "The database is not available",
        [335544472] = "The user name or the password is not right",
        [335544578] = "There is no such column",
        [335544580] = "There is no such table",
        [335544634] = "The SQL has a mistake",
        [335544652] = "Several rows came where only one can be",
        [335544665] = "The value is there already",
        [335544778] = "A number was divided by zero",
        [335544779] = "A whole number is too large",
        [335544800] = "Firebird allows no more than 256 tables in one question, and this one needs more",
        [335544914] = "A text is too long",
        [335544916] = "A number does not fit its type",
        [335545033] = "Firebird allows this length, and got that one",
        [335545106] = "The server and ScOWL do not agree on encryption",
        [335545214] = "A text cannot be read as a date and time",
    };

    /// <summary>Reads the outcome of a request. It is null when all went well.</summary>
    internal static DatabaseException? Read(WireStream stream)
    {
        List<string> parts = [];
        bool hasFailed = false;
        for (int kind = stream.ReadNumber(); kind != End; kind = stream.ReadNumber())
        {
            switch (kind)
            {
                case Code:
                case Warning:
                    int code = stream.ReadNumber();
                    hasFailed |= kind == Code && code != 0;
                    if (code != 0 && !Introductions.Contains(code))
                    {
                        parts.Add(Sentences.GetValueOrDefault(code, $"Firebird's error {code.ToString(CultureInfo.InvariantCulture)}"));
                    }

                    break;
                case Number:
                    parts.Add(stream.ReadNumber().ToString(CultureInfo.InvariantCulture));
                    break;
                default:
                    parts.Add(System.Text.Encoding.UTF8.GetString(stream.ReadBytes()));
                    break;
            }
        }

        return hasFailed ? new DatabaseException($"{string.Join(": ", parts)}.") : null;
    }
}
