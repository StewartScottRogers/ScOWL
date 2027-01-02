using System.Text;

namespace ScOWL.Nest;

/// <summary>
/// The CSV in which the rows of a backup dataset are carried to other engines. A missing value is an empty field, and
/// an empty text is two quotes, so the two stay different. Both ways read and write one row at a time.
/// </summary>
public static class RowFiles
{
    private static readonly System.Buffers.SearchValues<char> NeedQuotes = System.Buffers.SearchValues.Create(",\"\r\n");

    /// <summary>Writes one row.</summary>
    /// <param name="csv">Where to write.</param>
    /// <param name="values">The values. Null is a missing value.</param>
    public static void Write(TextWriter csv, IReadOnlyList<string?> values)
    {
        ArgumentNullException.ThrowIfNull(csv);
        ArgumentNullException.ThrowIfNull(values);
        for (int number = 0; number < values.Count; number++)
        {
            if (number > 0)
            {
                csv.Write(',');
            }

            if (values[number] is { } value)
            {
                if (value.Length == 0 || value.AsSpan().ContainsAny(NeedQuotes))
                {
                    csv.Write('"');
                    csv.Write(value.Replace("\"", "\"\"", StringComparison.Ordinal));
                    csv.Write('"');
                }
                else
                {
                    csv.Write(value);
                }
            }
        }

        csv.Write('\n');
    }

    /// <summary>Reads the rows, as they are asked for.</summary>
    /// <param name="csv">The text.</param>
    /// <returns>The rows. Null is a missing value.</returns>
    public static IEnumerable<IReadOnlyList<string?>> Read(TextReader csv)
    {
        ArgumentNullException.ThrowIfNull(csv);
        List<string?> values = [];
        StringBuilder field = new();
        bool quoted = false;
        bool wasQuoted = false;
        for (int read = csv.Read(); read >= 0; read = csv.Read())
        {
            char next = (char)read;
            if (quoted)
            {
                if (next != '"')
                {
                    field.Append(next);
                }
                else if (csv.Peek() == '"')
                {
                    field.Append((char)csv.Read());
                }
                else
                {
                    quoted = false;
                }
            }
            else if (next == '"')
            {
                quoted = wasQuoted = true;
            }
            else if (next is ',' or '\n')
            {
                values.Add(field.Length > 0 || wasQuoted ? field.ToString() : null);
                field.Clear();
                wasQuoted = false;
                if (next == '\n')
                {
                    yield return values;
                    values = [];
                }
            }
            else
            {
                field.Append(next);
            }
        }

        // Every row ends with a line end, so anything left over is a file that was cut off.
        if (quoted || wasQuoted || field.Length > 0 || values.Count > 0)
        {
            throw new NestException(NestExitCode.Failed, "A CSV file ends in the middle of a row.", "Look at the downloaded file.");
        }
    }
}
