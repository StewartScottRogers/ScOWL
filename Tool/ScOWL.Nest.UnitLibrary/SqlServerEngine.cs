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
}
