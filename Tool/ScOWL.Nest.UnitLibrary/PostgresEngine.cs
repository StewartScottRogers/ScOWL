namespace ScOWL.Nest;

/// <summary>PostgreSQL in a container.</summary>
/// <param name="repository">Where the Dockerfile is.</param>
/// <param name="storage">Where downloads go.</param>
/// <param name="description">What engine.json says.</param>
public sealed class PostgresEngine(NestRepository repository, NestStorage storage, EngineDescription description) : ContainerEngine(repository, storage, description)
{
    /// <inheritdoc/>
    public override string Name => "postgres";

    /// <inheritdoc/>
    protected override SqlDialect Dialect => SqlDialect.Postgres;

    /// <inheritdoc/>
    protected override int Port => 5432;

    /// <inheritdoc/>
    protected override IReadOnlyList<string> ServerCommand => ["postgres"];

    /// <inheritdoc/>
    protected override string WriteLoadScript(Dataset dataset, IEnumerable<string> statements)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        string database = Dialect.QuoteTable(dataset.DatabaseName);

        // A dump drops and makes its own database, so there has to be one to drop.
        IEnumerable<string> data = dataset.Description.Backup is null
            ? [$"\\connect {database}\n", "BEGIN;\n", .. statements.Select(statement => $"{statement};\n"), "COMMIT;\n"]
            : ["\\i /nest/data.bak\n", $"\\connect {database}\n"];
        return string.Concat(
        [
            $"CREATE DATABASE {database};\n",
            .. data,
            $"CREATE ROLE reader LOGIN PASSWORD '{ReaderPassword}';\n",
            "GRANT pg_read_all_data TO reader;\n",
            "ALTER ROLE reader SET default_transaction_read_only = on;\n",
            "VACUUM ANALYZE;\n",
        ]);
    }

    /// <inheritdoc/>
    protected override RunningDatabase Connect(Dataset dataset, string container, string port)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        string server = $"Host=127.0.0.1;Port={port};Database={dataset.DatabaseName}";
        return new RunningDatabase(
            $"{Name}/{dataset.Name}",
            container,
            $"{server};Username=reader;Password={ReaderPassword}",
            $"{server};Username=postgres;Password={AdminPassword}",
            ListParts(dataset, port));
    }

    /// <inheritdoc/>
    protected override IReadOnlyList<string> AskArguments(Dataset dataset, string container, string sql)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        return
        [
            "--env", $"PGPASSWORD={ReaderPassword}", container,
            "psql", "-X", "-A", "-t", "-q", "-v", "ON_ERROR_STOP=1", "-h", "localhost", "-U", "reader", "-d", dataset.DatabaseName, "-c", sql,
        ];
    }
}
