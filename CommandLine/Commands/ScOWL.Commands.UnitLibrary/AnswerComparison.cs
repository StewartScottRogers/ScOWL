namespace ScOWL.Commands;

/// <summary>Compares the answer to a question with the one that somebody expects.</summary>
internal static class AnswerComparison
{
    /// <summary>Says what differs.</summary>
    /// <param name="expected">The rows to expect, with the names first.</param>
    /// <param name="actual">The rows of the answer, with the names first.</param>
    /// <param name="hasOrder">Whether the question says in which order the rows come.</param>
    /// <returns>A line for each kind of difference. There are none when the answer is right.</returns>
    internal static IReadOnlyList<string> FindDifferences(
        IReadOnlyList<IReadOnlyList<string>> expected, IReadOnlyList<IReadOnlyList<string>> actual, bool hasOrder)
    {
        if (expected.Count == 0)
        {
            return ["The file with the expected answer is empty. It needs at least the line with the names."];
        }

        if (!expected[0].SequenceEqual(actual[0]))
        {
            return [$"The names are {CsvTable.Write(actual[0])}, and expected were {CsvTable.Write(expected[0])}."];
        }

        string[] expectedRows = [.. expected.Skip(1).Select(CsvTable.Write)];
        string[] actualRows = [.. actual.Skip(1).Select(CsvTable.Write)];
        string[] differences = [.. Describe("missing", Subtract(expectedRows, actualRows)), .. Describe("too many", Subtract(actualRows, expectedRows))];
        if (differences.Length > 0 || !hasOrder || expectedRows.SequenceEqual(actualRows))
        {
            return differences;
        }

        int first = Enumerable.Range(0, expectedRows.Length).First(index => expectedRows[index] != actualRows[index]);
        return [$"The rows are right, but not their order. Row {first + 1} is {actualRows[first]}, and expected was {expectedRows[first]}."];
    }

    // A row that is there twice has to be expected twice.
    private static List<string> Subtract(string[] rows, string[] others)
    {
        Dictionary<string, int> left = others.CountBy(row => row).ToDictionary();
        List<string> rest = [];
        foreach (string row in rows)
        {
            int count = left.GetValueOrDefault(row);
            if (count == 0)
            {
                rest.Add(row);
            }
            else
            {
                left[row] = count - 1;
            }
        }

        return rest;
    }

    private static IEnumerable<string> Describe(string kind, List<string> rows) => rows.Count switch
    {
        0 => [],
        1 => [$"1 row {kind}: {rows[0]}"],
        _ => [$"{rows.Count} rows {kind}. The first: {rows[0]}"],
    };
}
