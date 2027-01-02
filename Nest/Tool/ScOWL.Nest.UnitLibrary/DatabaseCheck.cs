using System.Data.Common;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace ScOWL.Nest;

/// <summary>
/// Checks a running copy through the same connection strings that agents get: the logins, the tables, every value, and
/// the known answers.
/// </summary>
/// <param name="engine">The engine.</param>
/// <param name="dataset">The dataset.</param>
/// <param name="database">A copy that is this check's own, because it writes to it.</param>
/// <param name="storage">Where the downloads are.</param>
public sealed class DatabaseCheck(IDatabaseEngine engine, Dataset dataset, RunningDatabase database, NestStorage storage)
{
    private const string HashFile = "hashes.json";
    private const string Probe = "nest_probe";
    private const int LongestQuery = 3 * 60 * 60;

    /// <summary>Gets how many rows were read and compared.</summary>
    public long RowsCompared { get; private set; }

    /// <summary>Gets what the values were compared with.</summary>
    public string ComparedWith => dataset.Description.Backup is not null ? $"the hashes in {HashFile}" : dataset.Description.Export is null ? "the source rows" : "the exported rows";

    /// <summary>Runs every check.</summary>
    /// <returns>What is wrong. Nothing when the database is right.</returns>
    public async Task<IReadOnlyList<string>> RunAsync()
    {
        List<string> wrong = [];
        await using (DbConnection admin = engine.CreateConnection(database.AdminConnection))
        {
            await admin.OpenAsync().ConfigureAwait(false);
            await CheckSchemaAsync(admin, wrong).ConfigureAwait(false);
        }

        // Values cannot be read from tables that are missing or different, and that is said once, above.
        bool isShaped = wrong.Count == 0;
        await using (DbConnection reader = engine.CreateConnection(database.Connection))
        {
            await reader.OpenAsync().ConfigureAwait(false);
            await CheckKnownAnswersAsync(reader, wrong).ConfigureAwait(false);
            if (isShaped && dataset.Description is { Backup: null, Export: { } export })
            {
                await CompareExportAsync(reader, export, wrong).ConfigureAwait(false);
            }
            else if (isShaped && dataset.Description.Backup is null)
            {
                await CompareRowsAsync(reader, wrong).ConfigureAwait(false);
            }
            else if (isShaped)
            {
                await CompareHashesAsync(reader, wrong).ConfigureAwait(false);
            }
        }

        await CheckLoginsAsync(wrong).ConfigureAwait(false);
        return wrong;
    }

    /// <summary>Writes down what each table of a backup holds.</summary>
    /// <returns>The file that was written.</returns>
    public async Task<string> RecordAsync()
    {
        await using DbConnection reader = engine.CreateConnection(database.Connection);
        await reader.OpenAsync().ConfigureAwait(false);
        Dictionary<string, string> hashes = [];
        foreach (DatasetTable table in dataset.Tables)
        {
            hashes[table.Name] = await HashAsync(reader, table).ConfigureAwait(false);
        }

        string file = Path.Combine(dataset.Folder, HashFile);
        await File.WriteAllTextAsync(file, NestJson.Write(hashes).ReplaceLineEndings("\n") + "\n").ConfigureAwait(false);
        return file;
    }

    private static DbCommand Command(DbConnection connection, string sql)
    {
        DbCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = LongestQuery;
        return command;
    }

    private async Task CheckKnownAnswersAsync(DbConnection reader, List<string> wrong)
    {
        IEnumerable<KnownAnswer> questions = dataset.Tables
            .Select(table => new KnownAnswer($"Rows in {table.Name}", $"SELECT COUNT(*) FROM {engine.QuoteTable(table.Name)}", table.Rows.ToString(CultureInfo.InvariantCulture)))
            .Concat(dataset.Description.Facts);
        foreach (KnownAnswer known in questions)
        {
            try
            {
                await using DbCommand command = Command(reader, known.Sql);
                string? answer = Convert.ToString(await command.ExecuteScalarAsync().ConfigureAwait(false), CultureInfo.InvariantCulture);
                if (!IsSame(answer, known.Answer))
                {
                    wrong.Add($"{known.About}: expected {known.Answer}, but it is {answer}");
                }
            }
            catch (DbException error)
            {
                wrong.Add($"{known.About}: {error.Message}");
            }
        }
    }

    // Engines write one number in several ways, such as 9.9, 9.90 and 232860.0.
    private static bool IsSame(string? answer, string expected) =>
        answer == expected
        || (decimal.TryParse(answer, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal given)
            && decimal.TryParse(expected, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal wanted)
            && given == wanted);

    // Each row of the source is crossed off when the database gives it. The order of rows means nothing.
    private async Task CompareRowsAsync(DbConnection reader, List<string> wrong)
    {
        bool approximate = engine.Name == "sqlite";
        string? download = dataset.Description.Download is { } source ? await storage.DownloadAsync(source.Url, source.Sha256).ConfigureAwait(false) : null;
        IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<System.Text.Json.JsonElement>>> expected = dataset.ReadRows(download);
        foreach (DatasetTable table in dataset.Tables)
        {
            Dictionary<string, int> left = [];
            foreach (IReadOnlyList<System.Text.Json.JsonElement> row in expected[table.Name])
            {
                // Oracle takes an empty text for a missing value.
                string text = Join(table.Columns.Select((column, number) => CellText.Of(row[number], column.Type, approximate)).Select(cell => engine.Name == "oracle" && cell?.Length == 0 ? null : cell));
                left[text] = left.GetValueOrDefault(text) + 1;
            }

            string? extra = null;
            await using DbCommand command = Command(reader, $"SELECT {string.Join(", ", table.Columns.Select(column => engine.QuoteColumn(column.Name)))} FROM {engine.QuoteTable(table.Name)}");
            await using DbDataReader rows = await command.ExecuteReaderAsync().ConfigureAwait(false);
            while (await rows.ReadAsync().ConfigureAwait(false))
            {
                RowsCompared++;
                string text = Join(table.Columns.Select((column, number) => CellText.Of(rows.GetValue(number), column.Type, approximate)));
                if (!left.TryGetValue(text, out int times))
                {
                    extra ??= text;
                }
                else if (times == 1)
                {
                    left.Remove(text);
                }
                else
                {
                    left[text] = times - 1;
                }
            }

            if (extra is not null || left.Count > 0)
            {
                wrong.Add($"Values in {table.Name}: the source has [{Show(left.Keys.FirstOrDefault())}] where the database has [{Show(extra)}]");
            }
        }
    }

    // A missing value and an empty text must not look alike.
    private static string Join(IEnumerable<string?> cells) => string.Join('\u001f', cells.Select(cell => cell ?? "\0"));

    private static string Show(string? row) => row is null ? "no such row" : row.Replace("\0", "NULL", StringComparison.Ordinal).Replace("\u001f", " | ", StringComparison.Ordinal);

    private async Task CompareHashesAsync(DbConnection reader, List<string> wrong)
    {
        string file = Path.Combine(dataset.Folder, HashFile);
        if (!File.Exists(file))
        {
            wrong.Add($"{HashFile} is missing: scowl-nest record {database.Database} writes it");
            return;
        }

        Dictionary<string, string> hashes = NestJson.Read<Dictionary<string, string>>(await File.ReadAllTextAsync(file).ConfigureAwait(false), file);
        foreach (DatasetTable table in dataset.Tables)
        {
            string hash = await HashAsync(reader, table).ConfigureAwait(false);
            if (hashes.GetValueOrDefault(table.Name) != hash)
            {
                wrong.Add($"Values in {table.Name} are not those of {HashFile}");
            }
        }
    }

    // The sum of the hashes of the rows, so that the order in which they come does not count.
    private async Task<string> HashAsync(DbConnection reader, DatasetTable table)
    {
        await using DbCommand command = Command(reader, $"SELECT {WriteAsText(table)} FROM {engine.QuoteTable(table.Name)}");
        await using DbDataReader rows = await command.ExecuteReaderAsync().ConfigureAwait(false);
        ulong[] sum = new ulong[4];
        while (await rows.ReadAsync().ConfigureAwait(false))
        {
            RowsCompared++;
            Add(sum, Join(Enumerable.Range(0, rows.FieldCount).Select(number => rows.IsDBNull(number) ? null : rows.GetString(number))));
        }

        return Write(sum);
    }

    private static void Add(ulong[] sum, string row)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(row));
        for (int part = 0; part < sum.Length; part++)
        {
            sum[part] = unchecked(sum[part] + BitConverter.ToUInt64(hash, part * 8));
        }
    }

    private static string Write(ulong[] sum) => string.Concat(sum.Select(part => part.ToString("x16", CultureInfo.InvariantCulture)));

    // Millions of rows do not fit in memory, so each side is one sum of the hashes of its rows.
    private async Task CompareExportAsync(DbConnection reader, DatasetExport export, List<string> wrong)
    {
        bool approximate = engine.Name == "sqlite";
        using ZipArchive zip = await ZipFile.OpenReadAsync(await storage.DownloadAsync(export.Url, export.Sha256).ConfigureAwait(false)).ConfigureAwait(false);
        foreach (DatasetTable table in dataset.Tables)
        {
            ulong[] expected = new ulong[4];
            foreach (IReadOnlyList<string?> row in ExportRows.Read(zip, table, engine.MomentDigits, engine.EmptyIsMissing))
            {
                Add(expected, Join(table.Columns.Select((column, number) => CellText.Of((object?)row[number], column.Type, approximate))));
            }

            ulong[] actual = new ulong[4];
            await using DbCommand command = Command(reader, $"SELECT {string.Join(", ", table.Columns.Select(column => engine.QuoteColumn(column.Name)))} FROM {engine.QuoteTable(table.Name)}");
            await using DbDataReader rows = await command.ExecuteReaderAsync().ConfigureAwait(false);
            while (await rows.ReadAsync().ConfigureAwait(false))
            {
                RowsCompared++;
                Add(actual, Join(table.Columns.Select((column, number) => CellText.Of(rows.GetValue(number), column.Type, approximate))));
            }

            if (Write(expected) != Write(actual))
            {
                wrong.Add($"Values in {table.Name} are not those of the export");
            }
        }
    }

    /// <summary>Writes the rows of a backup to a zip with a CSV file for each table, for other engines to load.</summary>
    /// <param name="file">The zip to make.</param>
    /// <returns>How many rows were written.</returns>
    public async Task<long> ExportAsync(string file)
    {
        await using DbConnection reader = engine.CreateConnection(database.Connection);
        await reader.OpenAsync().ConfigureAwait(false);
        long written = 0;
        await using (FileStream stream = File.Create(file))
        {
            using ZipArchive zip = new(stream, ZipArchiveMode.Create);
            foreach (DatasetTable table in dataset.Tables)
            {
                await using StreamWriter csv = new(zip.CreateEntry($"{table.Name}.csv").Open(), new UTF8Encoding(false));
                RowFiles.Write(csv, [.. table.Columns.Select(column => column.Name)]);
                await using DbCommand command = Command(reader, $"SELECT {WriteAsText(table)} FROM {engine.QuoteTable(table.Name)}");
                await using DbDataReader rows = await command.ExecuteReaderAsync().ConfigureAwait(false);
                long count = 0;
                while (await rows.ReadAsync().ConfigureAwait(false))
                {
                    RowFiles.Write(csv, [.. Enumerable.Range(0, rows.FieldCount).Select(number => rows.IsDBNull(number) ? null : rows.GetString(number))]);
                    count++;
                }

                if (count != table.Rows)
                {
                    throw new NestException(NestExitCode.Failed, $"{table.Name} gave {count} rows, and tables.json says {table.Rows}.", $"scowl-nest verify {database.Database}");
                }

                written += count;
            }
        }

        return written;
    }

    // The server writes every value as text, so that types that .NET has no class for are compared as well.
    private string WriteAsText(DatasetTable table)
    {
        if (engine.Name == "postgres")
        {
            return string.Join(", ", table.Columns.Select(column => $"CAST({engine.QuoteColumn(column.Name)} AS text)"));
        }

        return string.Join(", ", table.Columns.Select(column =>
        {
            string name = engine.QuoteColumn(column.Name);
            return column.Type.Split('(')[0] switch
            {
                "geography" or "hierarchyid" => $"CONVERT(nvarchar(max), CONVERT(varbinary(max), {name}), 1)",
                "binary" or "varbinary" or "timestamp" or "rowversion" => $"CONVERT(nvarchar(max), CONVERT(varbinary(max), {name}), 1)",
                "datetime" or "datetime2" or "smalldatetime" or "date" or "time" or "datetimeoffset" => $"CONVERT(nvarchar(max), {name}, 126)",
                "money" or "smallmoney" => $"CONVERT(nvarchar(max), {name}, 2)",
                "float" or "real" => $"CONVERT(nvarchar(max), {name}, 3)",
                _ => $"CONVERT(nvarchar(max), {name})",
            };
        }));
    }

    private async Task CheckSchemaAsync(DbConnection admin, List<string> wrong)
    {
        // A dataset's own name has no schema, and a backup's has one.
        string Name(string schema, string table) => schema.Length > 0 && dataset.Tables.Any(candidate => candidate.Name.Contains('.', StringComparison.Ordinal)) ? $"{schema}.{table}" : table;
        List<string[]> columns = await ReadAsync(admin, engine.Catalog.Columns).ConfigureAwait(false);
        List<string[]> keys = await ReadAsync(admin, engine.Catalog.PrimaryKeys).ConfigureAwait(false);
        List<string[]> links = await ReadAsync(admin, engine.Catalog.ForeignKeys).ConfigureAwait(false);
        ILookup<string, string[]> columnsOf = columns.ToLookup(row => Name(row[0], row[1]));
        ILookup<string, string[]> keyOf = keys.ToLookup(row => Name(row[0], row[1]));
        ILookup<string, string[]> linksOf = links.ToLookup(row => Name(row[0], row[1]));

        foreach (string extra in columnsOf.Select(group => group.Key).Except(dataset.Tables.Select(table => table.Name)))
        {
            wrong.Add($"The database has a table {extra} that tables.json does not");
        }

        foreach (DatasetTable table in dataset.Tables)
        {
            void Compare(string what, IEnumerable<string> expected, IEnumerable<string> actual)
            {
                string wanted = string.Join("; ", expected);
                string found = string.Join("; ", actual);
                if (wanted != found)
                {
                    wrong.Add($"{what} of {table.Name}: tables.json says [{wanted}], but the database has [{found}]");
                }
            }

            Compare(
                "Columns",
                table.Columns.Select(column => $"{column.Name} {(dataset.Description.Backup is null ? engine.CatalogType(column.Type) : column.Type)}{(column.Nullable ? " null" : string.Empty)}"),
                columnsOf[table.Name].Select(row => $"{row[2]} {row[3]}{(row[4] == "1" ? " null" : string.Empty)}"));
            Compare("The key", table.PrimaryKey ?? [], keyOf[table.Name].Select(row => row[2]));
            Compare(
                "The links",
                (table.ForeignKeys ?? []).Select(link => $"{string.Join(',', link.Columns)} to {link.Table}({string.Join(',', link.References)})").Order(StringComparer.Ordinal),
                linksOf[table.Name].GroupBy(row => row[2])
                    .Select(link => $"{string.Join(',', link.Select(row => row[3]))} to {Name(link.First()[4], link.First()[5])}({string.Join(',', link.Select(row => row[6]))})")
                    .Order(StringComparer.Ordinal));
        }
    }

    private static async Task<List<string[]>> ReadAsync(DbConnection connection, string sql)
    {
        await using DbCommand command = Command(connection, sql);
        await using DbDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        List<string[]> rows = [];
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            // Oracle gives an empty schema as a missing value.
            rows.Add([.. Enumerable.Range(0, reader.FieldCount).Select(number => Convert.ToString(reader.GetValue(number), CultureInfo.InvariantCulture)!)]);
        }

        return rows;
    }

    private async Task CheckLoginsAsync(List<string> wrong)
    {
        string table = engine.QuoteTable(dataset.Tables[0].Name);
        foreach (string write in (string[])[$"CREATE TABLE {Probe} (x INTEGER)", $"DELETE FROM {table} WHERE 1 = 0"])
        {
            if (await TryAsync(database.Connection, write).ConfigureAwait(false) is null)
            {
                wrong.Add($"The connection that can only read ran: {write}");
            }
        }

        foreach (string write in (string[])[$"CREATE TABLE {Probe}_admin (x INTEGER)", $"INSERT INTO {Probe}_admin VALUES (1)"])
        {
            if (await TryAsync(database.AdminConnection, write).ConfigureAwait(false) is { } error)
            {
                wrong.Add($"The admin connection cannot write: {error}");
                return;
            }
        }
    }

    private async Task<string?> TryAsync(string connectionString, string sql)
    {
        try
        {
            await using DbConnection connection = engine.CreateConnection(connectionString);
            await connection.OpenAsync().ConfigureAwait(false);
            await using DbCommand command = Command(connection, sql);
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
            return null;
        }
        catch (DbException error)
        {
            return error.Message;
        }
    }
}
