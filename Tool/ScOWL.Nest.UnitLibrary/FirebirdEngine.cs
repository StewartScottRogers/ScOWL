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
    protected override string WriteLoadScript(Dataset dataset, IEnumerable<string> statements)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        return string.Concat(
        [
            $"CREATE DATABASE '{PathOf(dataset)}' USER 'SYSDBA' DEFAULT CHARACTER SET UTF8;\n",

            // A new table can link to rows only once those are committed, and they to their table likewise.
            .. statements.Select(statement => statement.StartsWith("CREATE ", StringComparison.Ordinal) ? $"COMMIT;\n{statement};\nCOMMIT;\n" : $"{statement};\n"),
            "COMMIT;\n",
            $"CREATE OR ALTER USER SYSDBA PASSWORD '{AdminPassword}';\n",
            $"CREATE USER reader PASSWORD '{ReaderPassword}';\n",
            .. dataset.Tables.Select(table => $"GRANT SELECT ON {Dialect.QuoteTable(table.Name)} TO USER reader;\n"),
            "COMMIT;\n",
        ]);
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
}
