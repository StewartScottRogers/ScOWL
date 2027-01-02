using System.Text.Json;
using System.Text.RegularExpressions;

namespace ScOWL.Nest;

/// <summary>
/// Reads the rows out of the INSERT statements of another database's script, so that they can fill every engine.
/// Everything else in the script is skipped, and so is a column that the table does not have.
/// </summary>
public static partial class SqlInserts
{
    /// <summary>Reads the rows of the tables.</summary>
    /// <param name="script">The script.</param>
    /// <param name="tables">The tables to read.</param>
    /// <returns>The rows of each table by its name. Each row has its values in the order of the columns.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<JsonElement>>> Read(string script, IReadOnlyList<DatasetTable> tables)
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentNullException.ThrowIfNull(tables);
        Dictionary<string, List<IReadOnlyList<JsonElement>>> rows = tables.ToDictionary(table => table.Name, _ => new List<IReadOnlyList<JsonElement>>(), StringComparer.OrdinalIgnoreCase);
        Dictionary<string, DatasetTable> byName = tables.ToDictionary(table => table.Name, StringComparer.OrdinalIgnoreCase);
        using IEnumerator<Token> tokens = Tokens().Matches(script)
            .Where(match => !match.Groups["comment"].Success)
            .Select(ReadToken)
            .GetEnumerator();

        Token Next() => tokens.MoveNext() ? tokens.Current : new Token(Kind.Mark, string.Empty);

        Token token = Next();
        while (token.Text.Length > 0 || token.Kind != Kind.Mark)
        {
            if (!token.Is("insert"))
            {
                token = Next();
                continue;
            }

            token = Next();
            if (token.Is("into"))
            {
                token = Next();
            }

            string name = token.Text.Split('.')[^1];
            for (token = Next(); token.Text == "."; token = Next())
            {
                name = Next().Text;
            }

            if (!byName.TryGetValue(name, out DatasetTable? table))
            {
                continue;
            }

            List<string>? columns = null;
            if (token.Text == "(")
            {
                columns = [];
                for (token = Next(); token.Text is not (")" or ""); token = Next())
                {
                    if (token.Text != ",")
                    {
                        columns.Add(token.Text);
                    }
                }

                token = Next();
            }

            if (!token.Is("values"))
            {
                throw Unreadable(table, $"'{token.Text}' stands where VALUES was expected");
            }

            do
            {
                if (Next().Text != "(")
                {
                    throw Unreadable(table, "'(' is missing after VALUES");
                }

                List<Token> values = [];
                for (token = Next(); token.Text != ")" || token.Kind != Kind.Mark; token = Next())
                {
                    if (token.Kind == Kind.Mark && token.Text == ",")
                    {
                        continue;
                    }

                    if (token.Kind == Kind.Mark || token.Kind == Kind.Quoted)
                    {
                        throw Unreadable(table, $"a value is '{token.Text}', not text, a number or NULL");
                    }

                    values.Add(token);
                }

                rows[table.Name].Add(ReadRow(table, columns, values));
                token = Next();
            }
            while (token is { Kind: Kind.Mark, Text: "," });
        }

        return rows.ToDictionary(pair => pair.Key, IReadOnlyList<IReadOnlyList<JsonElement>> (pair) => pair.Value);
    }

    private static IReadOnlyList<JsonElement> ReadRow(DatasetTable table, List<string>? columns, List<Token> values)
    {
        if (values.Count != (columns?.Count ?? table.Columns.Count))
        {
            throw Unreadable(table, $"a row has {values.Count} values");
        }

        return [.. table.Columns.Select((column, number) =>
        {
            int at = columns?.FindIndex(name => string.Equals(name, column.Name, StringComparison.OrdinalIgnoreCase)) ?? number;

            // A name that is spelled wrong in tables.json would otherwise load as nothing but NULL.
            return at < 0 ? throw Unreadable(table, $"an INSERT has no column {column.Name}")
                : values[at].Is("null") ? default : ScriptValue.Read(column.Type, values[at].Text);
        })];
    }

    private static NestException Unreadable(DatasetTable table, string why) =>
        new(NestExitCode.Failed, $"The script's rows for {table.Name} cannot be read: {why}.", "Compare tables.json with the script.");

    private static Token ReadToken(Match match) =>
        match.Groups["string"] is { Success: true } text ? new Token(Kind.String, text.Value.Replace("''", "'", StringComparison.Ordinal))
        : match.Groups["quoted"] is { Success: true } quoted ? new Token(Kind.Quoted, quoted.Value)
        : match.Groups["word"] is { Success: true } word ? new Token(Kind.Word, word.Value)
        : new Token(Kind.Mark, match.Value);

    [GeneratedRegex("""(?<comment>--[^\n]*|/\*.*?\*/)|N?'(?<string>(?:''|[^'])*)'|"(?<quoted>[^"]*)"|\[(?<quoted>[^\]]*)\]|(?<word>(?:[\w.+]|-(?!-))+)|\S""", RegexOptions.Singleline)]
    private static partial Regex Tokens();

    private enum Kind
    {
        Mark,
        Word,
        Quoted,
        String,
    }

    private readonly record struct Token(Kind Kind, string Text)
    {
        public bool Is(string word) => Kind == Kind.Word && string.Equals(Text, word, StringComparison.OrdinalIgnoreCase);
    }
}
