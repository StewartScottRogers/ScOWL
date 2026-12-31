using System.Text;
using ScOWL.Foundation;

namespace ScOWL.Commands;

/// <summary>Reads CSV. It does not matter which values have quotation marks, or how the lines end.</summary>
internal static class CsvTable
{
    /// <summary>Reads the rows, the one with the names included.</summary>
    /// <param name="text">The CSV.</param>
    /// <returns>The values of each row.</returns>
    /// <exception cref="ScOWLException">A quotation mark has no end.</exception>
    internal static IReadOnlyList<IReadOnlyList<string>> Read(string text)
    {
        string content = text.ReplaceLineEndings("\n");
        List<IReadOnlyList<string>> rows = [];
        List<string> row = [];
        StringBuilder value = new();
        bool isQuoted = false;
        for (int index = 0; index < content.Length; index++)
        {
            char character = content[index];
            if (character == '"')
            {
                // Inside quotation marks, two of them stand for one.
                if (isQuoted && index + 1 < content.Length && content[index + 1] == '"')
                {
                    value.Append(character);
                    index++;
                }
                else
                {
                    isQuoted = !isQuoted;
                }
            }
            else if (!isQuoted && (character is ',' or '\n'))
            {
                row.Add(value.ToString());
                value.Clear();
                if (character == '\n')
                {
                    rows.Add(row);
                    row = [];
                }
            }
            else
            {
                value.Append(character);
            }
        }

        if (isQuoted)
        {
            throw new ScOWLException("a quotation mark in it has no end.");
        }

        // The last line may lack an end.
        if (value.Length > 0 || row.Count > 0)
        {
            rows.Add([.. row, value.ToString()]);
        }

        return rows;
    }

    /// <summary>Writes one row on one line, so that a person can look for it in a file.</summary>
    /// <param name="row">The values.</param>
    /// <returns>The line.</returns>
    internal static string Write(IReadOnlyList<string> row) => string.Join(',', row.Select(Quote)).Replace("\n", "\\n", StringComparison.Ordinal);

    /// <summary>Puts quotation marks around a value that needs them.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The value as CSV has it.</returns>
    internal static string Quote(string value) =>
        value.AsSpan().IndexOfAny("\",\r\n") < 0 ? value : $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
}
