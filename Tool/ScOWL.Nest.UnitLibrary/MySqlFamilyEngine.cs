using MySqlConnector;
using System.Data.Common;

namespace ScOWL.Nest;

/// <summary>A server that speaks MySQL's protocol and SQL, in a container.</summary>
/// <param name="repository">Where the Dockerfile is.</param>
/// <param name="storage">Where downloads go.</param>
/// <param name="description">What engine.json says.</param>
public abstract class MySqlFamilyEngine(NestRepository repository, NestStorage storage, EngineDescription description) : ContainerEngine(repository, storage, description)
{
    /// <inheritdoc/>
    protected override SqlDialect Dialect => SqlDialect.MySql;

    /// <inheritdoc/>
    protected override int Port => 3306;

    /// <summary>Gets the name of the command line program inside the image.</summary>
    protected abstract string Client { get; }

    /// <inheritdoc/>
    protected override string WriteLoadScript(Dataset dataset, IEnumerable<string> statements)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        string database = Dialect.QuoteTable(dataset.DatabaseName);
        return string.Concat(
        [
            $"CREATE DATABASE {database};\n",
            $"USE {database};\n",

            // Rows that link to rows further down the same table are checked too early otherwise.
            "SET FOREIGN_KEY_CHECKS = 0;\n",
            "BEGIN;\n",
            .. statements.Select(statement => $"{statement};\n"),
            "COMMIT;\n",
            $"CREATE USER 'reader'@'%' IDENTIFIED BY '{ReaderPassword}';\n",
            $"GRANT SELECT, SHOW VIEW ON {database}.* TO 'reader'@'%';\n",
            $"CREATE USER IF NOT EXISTS 'root'@'%' IDENTIFIED BY '{AdminPassword}';\n",
            $"ALTER USER 'root'@'%' IDENTIFIED BY '{AdminPassword}';\n",
            "GRANT ALL ON *.* TO 'root'@'%' WITH GRANT OPTION;\n",
            $"ALTER USER 'root'@'localhost' IDENTIFIED BY '{AdminPassword}';\n",
        ]);
    }

    /// <inheritdoc/>
    protected override RunningDatabase Connect(Dataset dataset, string container, string port)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        string server = $"Server=127.0.0.1;Port={port};Database={dataset.DatabaseName}";
        return new RunningDatabase(
            $"{Name}/{dataset.Name}",
            container,
            $"{server};User ID=reader;Password={ReaderPassword}",
            $"{server};User ID=root;Password={AdminPassword}",
            ListParts(dataset, port));
    }

    /// <inheritdoc/>
    protected override IReadOnlyList<string> AskArguments(Dataset dataset, string container, string sql)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        return
        [
            "--env", $"MYSQL_PWD={ReaderPassword}", container,
            Client, "--protocol=TCP", "-h127.0.0.1", "-ureader", "-N", "-B", "-r", "--default-character-set=utf8mb4", dataset.DatabaseName, "-e", sql,
        ];
    }

    /// <inheritdoc/>
    public override CatalogQueries Catalog { get; } = new(
        """
        SELECT '', TABLE_NAME, COLUMN_NAME, CASE WHEN DATA_TYPE = 'int' THEN 'int' ELSE COLUMN_TYPE END, CASE WHEN IS_NULLABLE = 'YES' THEN 1 ELSE 0 END
        FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() ORDER BY TABLE_NAME, ORDINAL_POSITION
        """,
        """
        SELECT '', TABLE_NAME, COLUMN_NAME FROM information_schema.KEY_COLUMN_USAGE
        WHERE TABLE_SCHEMA = DATABASE() AND CONSTRAINT_NAME = 'PRIMARY' ORDER BY TABLE_NAME, ORDINAL_POSITION
        """,
        """
        SELECT '', TABLE_NAME, CONSTRAINT_NAME, COLUMN_NAME, '', REFERENCED_TABLE_NAME, REFERENCED_COLUMN_NAME
        FROM information_schema.KEY_COLUMN_USAGE WHERE TABLE_SCHEMA = DATABASE() AND REFERENCED_TABLE_NAME IS NOT NULL
        ORDER BY TABLE_NAME, CONSTRAINT_NAME, ORDINAL_POSITION
        """);

    /// <inheritdoc/>
    public override string CatalogType(string type) => CatalogTypes.Fill(new Dictionary<string, string> { ["int"] = "int", ["bool"] = "tinyint(1)", ["date"] = "date", ["datetime"] = "datetime", ["text"] = "varchar{0}", ["decimal"] = "decimal{0}" }, type);

    /// <inheritdoc/>
    public override DbConnection CreateConnection(string connectionString) => new MySqlConnection(connectionString);
}
