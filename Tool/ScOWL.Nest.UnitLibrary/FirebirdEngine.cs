using System.Data.Common;
using FirebirdSql.Data.FirebirdClient;

namespace ScOWL.Nest;

/// <summary>Firebird in a container.</summary>
/// <param name="repository">Where the Dockerfile is.</param>
/// <param name="storage">Where downloads go.</param>
/// <param name="description">What engine.json says.</param>
public sealed class FirebirdEngine(NestRepository repository, NestStorage storage, EngineDescription description) : ContainerEngine(repository, storage, description)
{
    /// <inheritdoc/>
    public override string Name => "firebird";

    /// <inheritdoc/>
    protected override SqlDialect Dialect => SqlDialect.Firebird;

    /// <inheritdoc/>
    protected override int Port => 3050;

    /// <inheritdoc/>
    protected override IReadOnlyList<string> ServerCommand => ["/opt/firebird/bin/firebird"];

    /// <inheritdoc/>
    protected override string? LogFile => "/opt/firebird/firebird.log";

    /// <inheritdoc/>
    protected override string WriteLoadScript(Dataset dataset, IEnumerable<string> statements)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        return string.Concat(
        [
            $"CREATE DATABASE '{PathOf(dataset)}' USER 'SYSDBA' DEFAULT CHARACTER SET UTF8;\n",

            // A new table can link to rows only once those are committed, and they to their table likewise.
            .. statements.Select(statement => statement.StartsWith("CREATE ", StringComparison.Ordinal) || statement.StartsWith("ALTER ", StringComparison.Ordinal) ? $"COMMIT;\n{statement};\nCOMMIT;\n" : $"{statement};\n"),
            "COMMIT;\n",
            $"CREATE OR ALTER USER SYSDBA PASSWORD '{AdminPassword}';\n",
            $"CREATE USER reader PASSWORD '{ReaderPassword}';\n",
            .. dataset.Tables.Select(table => $"GRANT SELECT ON {Dialect.QuoteTable(table.Name)} TO USER reader;\n"),
            "COMMIT;\n",
        ]);
    }

    // Firebird reads no CSV, so the file that it is given holds an INSERT for each row.
    /// <inheritdoc/>
    protected override string WriteCopy(DatasetTable table, string file) => $"IN '{file}';\nCOMMIT";

    /// <inheritdoc/>
    protected override void WriteExportRow(TextWriter csv, DatasetTable table, IReadOnlyList<string?> row)
    {
        ArgumentNullException.ThrowIfNull(csv);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(row);
        csv.Write($"INSERT INTO {QuoteTable(table.Name)} VALUES ({string.Join(", ", row.Select((value, number) => Literal(value, table.Columns[number].Type)))});\n");
    }

    /// <inheritdoc/>
    public override int MomentDigits => 4;

    // isql drops the carriage return of a line break, so another character stands for it until the server has the text.
    private static string Literal(string? value, string type) =>
        value is not null && value.Contains('\r', StringComparison.Ordinal)
            ? $"REPLACE({Pieces(value.Replace('\r', Placeholder), type)}, '{Placeholder}', ASCII_CHAR(13))"
            : Pieces(value, type);

    private const char Placeholder = '\uE000';

    // One literal holds at most 32,765 bytes, so a long text is joined from pieces.
    private static string Pieces(string? value, string type)
    {
        if (value is null)
        {
            return "NULL";
        }

        if (type == "bool")
        {
            return value == "1" ? "TRUE" : "FALSE";
        }

        static string Quoted(IEnumerable<char> text) => $"'{string.Concat(text).Replace("'", "''", StringComparison.Ordinal)}'";
        const int Piece = 8000;
        if (value.Length <= Piece)
        {
            return Quoted(value);
        }

        List<string> pieces = [];
        for (int start = 0; start < value.Length;)
        {
            int length = Math.Min(Piece, value.Length - start);
            if (start + length < value.Length && char.IsHighSurrogate(value[start + length - 1]))
            {
                length--;
            }

            pieces.Add(Quoted(value.Substring(start, length)));
            start += length;
        }

        return $"CAST({pieces[0]} AS BLOB SUB_TYPE TEXT) || {string.Join(" || ", pieces.Skip(1))}";
    }

    /// <inheritdoc/>
    protected override RunningDatabase Connect(Dataset dataset, string container, string port)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        string server = $"DataSource=127.0.0.1;Port={port};Database={PathOf(dataset)};Charset=UTF8";
        Dictionary<string, string> parts = new(ListParts(dataset, port)) { ["database"] = PathOf(dataset) };
        return new RunningDatabase(
            $"{Name}/{dataset.Name}",
            container,
            $"{server};User=reader;Password={ReaderPassword}",
            $"{server};User=SYSDBA;Password={AdminPassword}",
            parts);
    }

    /// <inheritdoc/>
    protected override IReadOnlyList<string> AskArguments(Dataset dataset, string container, string sql)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        return
        [
            container, "sh", "-c",
            $"printf 'SET HEADING OFF;\\n%s;\\n' \"$1\" | /opt/firebird/bin/isql -bail -q -ch UTF8 -user reader -password {ReaderPassword} inet://localhost/{PathOf(dataset)}",
            "sh", sql,
        ];
    }

    private static string PathOf(Dataset dataset) => $"/nest-data/{dataset.DatabaseName}.fdb";

    /// <inheritdoc/>
    public override CatalogQueries Catalog { get; } = new(
        """
        SELECT '', TRIM(r.RDB$RELATION_NAME), TRIM(r.RDB$FIELD_NAME), CASE
            WHEN f.RDB$FIELD_TYPE = 261 THEN 'BLOB SUB_TYPE TEXT'
            WHEN f.RDB$FIELD_TYPE = 37 THEN 'VARCHAR(' || f.RDB$CHARACTER_LENGTH || ')'
            WHEN f.RDB$FIELD_SUB_TYPE IN (1, 2) THEN 'DECIMAL(' || f.RDB$FIELD_PRECISION || ',' || (-f.RDB$FIELD_SCALE) || ')'
            WHEN f.RDB$FIELD_TYPE = 8 THEN 'INTEGER'
            WHEN f.RDB$FIELD_TYPE = 16 THEN 'BIGINT'
            WHEN f.RDB$FIELD_TYPE = 23 THEN 'BOOLEAN'
            WHEN f.RDB$FIELD_TYPE = 12 THEN 'DATE'
            WHEN f.RDB$FIELD_TYPE = 35 THEN 'TIMESTAMP'
            ELSE 'type ' || f.RDB$FIELD_TYPE END, CASE WHEN r.RDB$NULL_FLAG = 1 THEN 0 ELSE 1 END
        FROM RDB$RELATION_FIELDS r JOIN RDB$FIELDS f ON f.RDB$FIELD_NAME = r.RDB$FIELD_SOURCE
        JOIN RDB$RELATIONS t ON t.RDB$RELATION_NAME = r.RDB$RELATION_NAME
        WHERE COALESCE(t.RDB$SYSTEM_FLAG, 0) = 0
        ORDER BY r.RDB$RELATION_NAME, r.RDB$FIELD_POSITION
        """,
        """
        SELECT '', TRIM(c.RDB$RELATION_NAME), TRIM(s.RDB$FIELD_NAME)
        FROM RDB$RELATION_CONSTRAINTS c JOIN RDB$INDEX_SEGMENTS s ON s.RDB$INDEX_NAME = c.RDB$INDEX_NAME
        WHERE c.RDB$CONSTRAINT_TYPE = 'PRIMARY KEY' ORDER BY c.RDB$RELATION_NAME, s.RDB$FIELD_POSITION
        """,
        """
        SELECT '', TRIM(c.RDB$RELATION_NAME), TRIM(c.RDB$CONSTRAINT_NAME), TRIM(s.RDB$FIELD_NAME), '', TRIM(o.RDB$RELATION_NAME), TRIM(os.RDB$FIELD_NAME)
        FROM RDB$RELATION_CONSTRAINTS c JOIN RDB$REF_CONSTRAINTS f ON f.RDB$CONSTRAINT_NAME = c.RDB$CONSTRAINT_NAME
        JOIN RDB$RELATION_CONSTRAINTS o ON o.RDB$CONSTRAINT_NAME = f.RDB$CONST_NAME_UQ
        JOIN RDB$INDEX_SEGMENTS s ON s.RDB$INDEX_NAME = c.RDB$INDEX_NAME
        JOIN RDB$INDEX_SEGMENTS os ON os.RDB$INDEX_NAME = o.RDB$INDEX_NAME AND os.RDB$FIELD_POSITION = s.RDB$FIELD_POSITION
        ORDER BY c.RDB$RELATION_NAME, c.RDB$CONSTRAINT_NAME, s.RDB$FIELD_POSITION
        """);

    /// <inheritdoc/>
    public override string CatalogType(string type) => CatalogTypes.Fill(new Dictionary<string, string> { ["int"] = "INTEGER", ["bigint"] = "BIGINT", ["moment"] = "TIMESTAMP", ["longtext"] = "BLOB SUB_TYPE TEXT", ["bool"] = "BOOLEAN", ["date"] = "DATE", ["datetime"] = "TIMESTAMP", ["text"] = "VARCHAR{0}", ["decimal"] = "DECIMAL{0}" }, type);

    /// <inheritdoc/>
    public override DbConnection CreateConnection(string connectionString) => new FbConnection(connectionString);
}
