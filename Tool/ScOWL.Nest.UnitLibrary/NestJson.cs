using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ScOWL.Nest;

/// <summary>How this program reads and writes JSON.</summary>
public static class NestJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    /// <summary>Reads a value, and names the file when it is wrong.</summary>
    /// <typeparam name="T">What to read.</typeparam>
    /// <param name="json">The text.</param>
    /// <param name="file">The file it came from.</param>
    /// <returns>The value.</returns>
    public static T Read<T>(string json, string file)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, Options) ?? throw new JsonException("it holds only null");
        }
        catch (JsonException exception)
        {
            throw new NestException(NestExitCode.Failed, $"{file} is wrong: {exception.Message}", $"Correct {file}.");
        }
    }

    /// <summary>Writes a value.</summary>
    /// <param name="value">What to write.</param>
    /// <returns>Indented JSON.</returns>
    public static string Write(object value) => JsonSerializer.Serialize(value, Options);
}
