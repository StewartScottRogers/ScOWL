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

            // A schema is a database of its own here.
            .. dataset.Tables.Where(table => table.Name.Contains('.', StringComparison.Ordinal)).Select(table => table.Name.Split('.')[0]).Distinct()
                .Select(schema => $"GRANT SELECT, SHOW VIEW ON {Dialect.QuoteColumn(schema)}.* TO 'reader'@'%';\n"),
            $"CREATE USER IF NOT EXISTS 'root'@'%' IDENTIFIED BY '{AdminPassword}';\n",
            $"ALTER USER 'root'@'%' IDENTIFIED BY '{AdminPassword}';\n",
            "GRANT ALL ON *.* TO 'root'@'%' WITH GRANT OPTION;\n",
            $"ALTER USER 'root'@'localhost' IDENTIFIED BY '{AdminPassword}';\n",
        ]);
    }

    // The server's escape is a backslash here whatever sql_mode says, and a missing value is \N.
    /// <inheritdoc/>
    protected override string WriteCopy(DatasetTable table, string file)
    {
        ArgumentNullException.ThrowIfNull(table);
        return $"LOAD DATA INFILE '{file}' INTO TABLE {QuoteTable(table.Name)} CHARACTER SET utf8mb4 FIELDS TERMINATED BY ',' ENCLOSED BY '\"' ESCAPED BY '\\'";
    }

    /// <inheritdoc/>
    protected override void WriteExportRow(TextWriter csv, DatasetTable table, IReadOnlyList<string?> row)
    {
        ArgumentNullException.ThrowIfNull(csv);
        ArgumentNullException.ThrowIfNull(row);
        csv.Write(string.Join(',', row.Select(value => value is null
            ? "\\N"
            : $"\"{value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"")));
        csv.Write('\n');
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
        SELECT CASE WHEN TABLE_SCHEMA = DATABASE() THEN '' ELSE TABLE_SCHEMA END, TABLE_NAME, COLUMN_NAME,
            CASE WHEN DATA_TYPE IN ('int', 'bigint') THEN DATA_TYPE ELSE COLUMN_TYPE END, CASE WHEN IS_NULLABLE = 'YES' THEN 1 ELSE 0 END
        FROM information_schema.COLUMNS WHERE TABLE_SCHEMA NOT IN ('mysql', 'information_schema', 'performance_schema', 'sys') ORDER BY TABLE_SCHEMA, TABLE_NAME, ORDINAL_POSITION
        """,
        """
        SELECT CASE WHEN TABLE_SCHEMA = DATABASE() THEN '' ELSE TABLE_SCHEMA END, TABLE_NAME, COLUMN_NAME FROM information_schema.KEY_COLUMN_USAGE
        WHERE TABLE_SCHEMA NOT IN ('mysql', 'information_schema', 'performance_schema', 'sys') AND CONSTRAINT_NAME = 'PRIMARY' ORDER BY TABLE_SCHEMA, TABLE_NAME, ORDINAL_POSITION
        """,
        """
        SELECT CASE WHEN TABLE_SCHEMA = DATABASE() THEN '' ELSE TABLE_SCHEMA END, TABLE_NAME, CONSTRAINT_NAME, COLUMN_NAME,
            CASE WHEN REFERENCED_TABLE_SCHEMA = DATABASE() THEN '' ELSE REFERENCED_TABLE_SCHEMA END, REFERENCED_TABLE_NAME, REFERENCED_COLUMN_NAME
        FROM information_schema.KEY_COLUMN_USAGE WHERE TABLE_SCHEMA NOT IN ('mysql', 'information_schema', 'performance_schema', 'sys') AND REFERENCED_TABLE_NAME IS NOT NULL
        ORDER BY TABLE_SCHEMA, TABLE_NAME, CONSTRAINT_NAME, ORDINAL_POSITION
        """);

    /// <inheritdoc/>
    public override string CatalogType(string type) => CatalogTypes.Fill(new Dictionary<string, string> { ["int"] = "int", ["bigint"] = "bigint", ["bool"] = "tinyint(1)", ["date"] = "date", ["datetime"] = "datetime", ["moment"] = "datetime(6)", ["text"] = "varchar{0}", ["longtext"] = "longtext", ["decimal"] = "decimal{0}" }, type);

    /// <inheritdoc/>
    public override DbConnection CreateConnection(string connectionString) => new MySqlConnection(connectionString);
}
