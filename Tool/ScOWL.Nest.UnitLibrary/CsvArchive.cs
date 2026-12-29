using System.Text;
using System.Text.Json;
using SharpCompress.Archives.SevenZip;

namespace ScOWL.Nest;

/// <summary>Reads the rows out of a 7z file that holds one CSV file for each table, named after it, with the column names in its first line.</summary>
public static class CsvArchive
{
    /// <summary>Reads the rows of the tables.</summary>
    /// <param name="archive">The 7z file.</param>
    /// <param name="tables">The tables to read.</param>
    /// <returns>The rows of each table by its name. Each row has its values in the order of the columns.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<JsonElement>>> Read(string archive, IReadOnlyList<DatasetTable> tables)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(tables);
        Dictionary<string, IReadOnlyList<IReadOnlyList<JsonElement>>> rows = [];
        using (var opened = SevenZipArchive.Open(archive))
        using (var entries = opened.ExtractAllEntries())
        {
            while (entries.MoveToNextEntry())
            {
                string name = Path.GetFileNameWithoutExtension(entries.Entry.Key!);
                if (tables.FirstOrDefault(table => table.Name == name) is { } table)
                {
                    using Stream stream = entries.OpenEntryStream();
                    using StreamReader text = new(stream, Encoding.UTF8);
                    rows[name] = ReadTable(text, table);
                }
            }
        }

        return tables.All(table => rows.ContainsKey(table.Name))
            ? rows
            : throw new NestException(NestExitCode.Failed, $"{archive} has no file for: {string.Join(", ", tables.Where(table => !rows.ContainsKey(table.Name)).Select(table => table.Name))}.", "Compare tables.json with the archive.");
    }

    /// <summary>Reads one table's CSV. An empty field is a missing value.</summary>
    /// <param name="csv">The text, whose first line names the columns.</param>
    /// <param name="table">The table.</param>
    /// <returns>The rows.</returns>
    public static IReadOnlyList<IReadOnlyList<JsonElement>> ReadTable(TextReader csv, DatasetTable table)
    {
        ArgumentNullException.ThrowIfNull(csv);
        ArgumentNullException.ThrowIfNull(table);
        List<string> header = ReadRecord(csv) ?? [];
        int[] places = [.. table.Columns.Select(column => header.IndexOf(column.Name))];
        if (places.Contains(-1))
        {
            throw new NestException(NestExitCode.Failed, $"The CSV of {table.Name} lacks a column of tables.json. It has: {string.Join(", ", header)}.", "Compare tables.json with the file.");
        }

        // The same values come back many times, so each is made once.
        Dictionary<(string Type, string Text), JsonElement> made = [];
        List<IReadOnlyList<JsonElement>> rows = [];
        while (ReadRecord(csv) is { } record)
        {
            if (record.Count != header.Count)
            {
                throw new NestException(NestExitCode.Failed, $"Row {rows.Count + 1} of {table.Name} has {record.Count} values, not {header.Count}.", "Look at that line of the CSV.");
            }

            JsonElement[] row = new JsonElement[places.Length];
            for (int number = 0; number < places.Length; number++)
            {
                (string Type, string Text) key = (table.Columns[number].Type, record[places[number]]);
                if (key.Text.Length > 0 && !made.TryGetValue(key, out row[number]))
                {
                    made[key] = row[number] = ScriptValue.Read(key.Type, key.Text);
                }
            }

            rows.Add(row);
        }

        return rows;
    }

    // A field in quotes may hold commas, line ends, and quotes written twice.
    private static List<string>? ReadRecord(TextReader csv)
    {
        if (csv.Peek() < 0)
        {
            return null;
        }

        List<string> fields = [];
        StringBuilder field = new();
        bool quoted = false;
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
                quoted = true;
            }
            else if (next == ',')
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else if (next == '\n')
            {
                break;
            }
            else if (next != '\r')
            {
                field.Append(next);
            }
        }

        if (quoted)
        {
            // The file is cut off, or a quote is not closed: the rest of it went into one field.
            throw new NestException(NestExitCode.Failed, "A CSV file ends inside quotes.", "Look at the downloaded file.");
        }

        fields.Add(field.ToString());
        return fields;
    }
}
