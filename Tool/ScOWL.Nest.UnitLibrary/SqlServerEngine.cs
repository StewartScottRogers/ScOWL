using System.Data.Common;
using Microsoft.Data.SqlClient;

namespace ScOWL.Nest;

/// <summary>SQL Server in a container.</summary>
/// <param name="repository">Where the Dockerfile is.</param>
/// <param name="storage">Where downloads go.</param>
/// <param name="description">What engine.json says.</param>
public sealed class SqlServerEngine(NestRepository repository, NestStorage storage, EngineDescription description) : ContainerEngine(repository, storage, description)
{
    /// <inheritdoc/>
    public override string Name => "sqlserver";

    /// <inheritdoc/>
    protected override SqlDialect Dialect => SqlDialect.SqlServer;

    /// <inheritdoc/>
    protected override int Port => 1433;

    /// <inheritdoc/>
    protected override IReadOnlyList<string> PlatformArguments => ["--platform", "linux/amd64"];

    /// <inheritdoc/>
    protected override IReadOnlyList<string> RunArguments => ["--env", $"MSSQL_MEMORY_LIMIT_MB={Description.MemoryMb - 512}"];

    /// <inheritdoc/>
    protected override IReadOnlyList<string> ServerCommand => ["/opt/mssql/bin/sqlservr"];

    /// <inheritdoc/>
    protected override string WriteLoadScript(Dataset dataset, IEnumerable<string> statements)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        string database = Dialect.QuoteTable(dataset.DatabaseName);
        List<string> batches = dataset.Description.Backup is { } backup
            ? [$"RESTORE DATABASE {database} FROM DISK = N'/nest/data.bak' WITH {string.Join(", ", (backup.Files ?? new Dictionary<string, string>()).Select(file => $"MOVE N'{file.Key}' TO N'/var/opt/mssql/data/{file.Value}'"))}"]
            : [$"CREATE DATABASE {database}", $"USE {database}", .. statements];
        batches.AddRange(
        [
            "USE master",
            $"CREATE LOGIN reader WITH PASSWORD = N'{ReaderPassword}', CHECK_POLICY = OFF, DEFAULT_DATABASE = {database}",
            $"USE {database}",
            "CREATE USER reader FOR LOGIN reader",
            "ALTER ROLE db_datareader ADD MEMBER reader",
            "GRANT VIEW DEFINITION TO reader",
            .. dataset.Description.Backup is null ? [] : (IEnumerable<string>)ShowEveryRow,
        ]);
        return string.Concat(batches.Select(batch => $"{batch}\nGO\n"));
    }

    // A backup can hide rows or values from a login like reader, and then every count it reads is wrong (decision 13).
    private static readonly string[] ShowEveryRow =
    [
        "GRANT UNMASK TO reader",
        "DECLARE @off nvarchar(max) = (SELECT STRING_AGG(CONVERT(nvarchar(max), N'ALTER SECURITY POLICY ' + QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name) + N' WITH (STATE = OFF)'), N'; ') FROM sys.security_policies); EXEC (@off)",
    ];

    // SQL Server on Linux cannot be told that a file is UTF-8, so it gets UTF-16.
    /// <inheritdoc/>
    protected override System.Text.Encoding ExportEncoding => System.Text.Encoding.Unicode;

    // In BULK INSERT's CSV an empty field is a missing value.
    /// <inheritdoc/>
    protected override string WriteCopy(DatasetTable table, string file)
    {
        ArgumentNullException.ThrowIfNull(table);
        return $"BULK INSERT {QuoteTable(table.Name)} FROM '{file}' WITH (FORMAT = 'CSV', FIELDQUOTE = '\"', DATAFILETYPE = 'widechar', ROWTERMINATOR = '\\n', KEEPNULLS, TABLOCK)";
    }

    /// <inheritdoc/>
    protected override RunningDatabase Connect(Dataset dataset, string container, string port)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        string server = $"Server=127.0.0.1,{port};Database={dataset.DatabaseName};TrustServerCertificate=yes";
        return new RunningDatabase(
            $"{Name}/{dataset.Name}",
            container,
            $"{server};UID=reader;PWD={ReaderPassword}",
            $"{server};UID=sa;PWD={AdminPassword}",
            ListParts(dataset, port));
    }

    /// <inheritdoc/>
    protected override IReadOnlyList<string> AskArguments(Dataset dataset, string container, string sql)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        return
        [
            container, "/opt/mssql-tools18/bin/sqlcmd", "-C", "-b", "-x", "-I", "-l", "2", "-h", "-1", "-W", "-f", "65001",
            "-S", "localhost", "-U", "reader", "-P", ReaderPassword, "-d", dataset.DatabaseName, "-Q", $"SET NOCOUNT ON; {sql}",
        ];
    }

    /// <inheritdoc/>
    public override CatalogQueries Catalog { get; } = new(
        """
        SELECT s.name, t.name, c.name, b.name + CASE
            WHEN b.name IN ('nvarchar', 'nchar') THEN '(' + IIF(c.max_length = -1, 'max', CONVERT(varchar(10), c.max_length / 2)) + ')'
            WHEN b.name IN ('varchar', 'char', 'varbinary', 'binary') THEN '(' + IIF(c.max_length = -1, 'max', CONVERT(varchar(10), c.max_length)) + ')'
            WHEN b.name IN ('decimal', 'numeric') THEN '(' + CONVERT(varchar(10), c.precision) + ',' + CONVERT(varchar(10), c.scale) + ')'
            ELSE '' END, CONVERT(int, c.is_nullable)
        FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id
        JOIN sys.columns c ON c.object_id = t.object_id
        JOIN sys.types u ON u.user_type_id = c.user_type_id
        JOIN sys.types b ON b.user_type_id = IIF(u.is_assembly_type = 1, u.user_type_id, u.system_type_id)
        ORDER BY s.name, t.name, c.column_id
        """,
        """
        SELECT s.name, t.name, c.name FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id
        JOIN sys.indexes i ON i.object_id = t.object_id AND i.is_primary_key = 1
        JOIN sys.index_columns k ON k.object_id = i.object_id AND k.index_id = i.index_id
        JOIN sys.columns c ON c.object_id = k.object_id AND c.column_id = k.column_id
        ORDER BY s.name, t.name, k.key_ordinal
        """,
        """
        SELECT s.name, t.name, f.name, c.name, rs.name, rt.name, rc.name
        FROM sys.foreign_keys f JOIN sys.foreign_key_columns k ON k.constraint_object_id = f.object_id
        JOIN sys.tables t ON t.object_id = f.parent_object_id JOIN sys.schemas s ON s.schema_id = t.schema_id
        JOIN sys.columns c ON c.object_id = k.parent_object_id AND c.column_id = k.parent_column_id
        JOIN sys.tables rt ON rt.object_id = k.referenced_object_id JOIN sys.schemas rs ON rs.schema_id = rt.schema_id
        JOIN sys.columns rc ON rc.object_id = k.referenced_object_id AND rc.column_id = k.referenced_column_id
        ORDER BY s.name, t.name, f.name, k.constraint_column_id
        """);

    /// <inheritdoc/>
    public override string CatalogType(string type) => CatalogTypes.Fill(new Dictionary<string, string> { ["int"] = "int", ["bigint"] = "bigint", ["moment"] = "datetime2", ["longtext"] = "nvarchar(max)", ["bool"] = "bit", ["date"] = "date", ["datetime"] = "datetime2", ["text"] = "nvarchar{0}", ["decimal"] = "decimal{0}" }, type);

    /// <inheritdoc/>
    public override DbConnection CreateConnection(string connectionString) => new SqlConnection(connectionString);
}
