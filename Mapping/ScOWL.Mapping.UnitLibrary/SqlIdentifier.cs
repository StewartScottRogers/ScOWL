using ScOWL.Databases.Abstractions;

namespace ScOWL.Mapping;

/// <summary>Reads the names of tables and columns as R2RML writes them, with or without double quotes.</summary>
internal static class SqlIdentifier
{
    internal static string Unquote(string name) =>
        name.Length >= 2 && name[0] == '"' && name[^1] == '"'
            ? name[1..^1].Replace("\"\"", "\"", StringComparison.Ordinal)
            : name;

    /// <summary>Writes a name so that the methods here read the same name again. As in SQL, only a plain one goes without quotes.</summary>
    internal static string Write(string name) =>
        name.All(character => char.IsLetterOrDigit(character) || character == '_') ? name : $"\"{name.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    internal static string Write(TableName table) => table.Schema is null ? Write(table.Name) : $"{Write(table.Schema)}.{Write(table.Name)}";

    internal static TableName ParseTable(string name)
    {
        List<string> parts = [];
        bool isQuoted = false;
        int start = 0;
        for (int index = 0; index < name.Length; index++)
        {
            if (name[index] == '"')
            {
                isQuoted = !isQuoted;
            }
            else if (name[index] == '.' && !isQuoted)
            {
                parts.Add(Unquote(name[start..index]));
                start = index + 1;
            }
        }

        parts.Add(Unquote(name[start..]));
        return parts switch
        {
            _ when isQuoted || parts.Contains(string.Empty) => throw new FormatException($"'{name}' is not a table name"),
            [string table] => new TableName(null, table),
            [string schema, string table] => new TableName(schema, table),
            _ => throw new FormatException($"the table name '{name}' has more parts than a schema and a name"),
        };
    }
}
