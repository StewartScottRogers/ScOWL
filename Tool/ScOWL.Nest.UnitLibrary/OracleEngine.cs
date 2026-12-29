using Oracle.ManagedDataAccess.Client;
using System.Data.Common;

namespace ScOWL.Nest;

/// <summary>Oracle Database Free in a container. The tables belong to the user nest; reader reads them without naming it.</summary>
/// <param name="repository">Where the Dockerfile is.</param>
/// <param name="storage">Where downloads go.</param>
/// <param name="description">What engine.json says.</param>
public sealed class OracleEngine(NestRepository repository, NestStorage storage, EngineDescription description) : ContainerEngine(repository, storage, description)
{
    private const string Service = "FREEPDB1";

    /// <inheritdoc/>
    public override string Name => "oracle";

    /// <inheritdoc/>
    protected override SqlDialect Dialect => SqlDialect.Oracle;

    /// <inheritdoc/>
    protected override int Port => 1521;

    /// <inheritdoc/>
    protected override IReadOnlyList<string> BuildArguments => ["--shm-size", "1g"];

    /// <inheritdoc/>
    protected override IReadOnlyList<string> RunArguments => ["--shm-size", "1g"];

    /// <inheritdoc/>
    protected override IReadOnlyList<string> ServerCommand => ["container-entrypoint.sh"];

    /// <inheritdoc/>
    protected override string WriteLoadScript(Dataset dataset, IEnumerable<string> statements)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        return string.Concat(
        [
            "WHENEVER SQLERROR EXIT FAILURE\n",
            "SET DEFINE OFF\n",
            "SET SQLBLANKLINES ON\n",
            "SET FEEDBACK OFF\n",
            $"ALTER SESSION SET CONTAINER = {Service};\n",
            $"CREATE USER nest IDENTIFIED BY \"{AdminPassword}\" QUOTA UNLIMITED ON USERS DEFAULT TABLESPACE USERS;\n",
            "GRANT CREATE SESSION, CREATE TABLE, CREATE VIEW TO nest;\n",
            "ALTER SESSION SET CURRENT_SCHEMA = nest;\n",
            "ALTER SESSION SET NLS_LENGTH_SEMANTICS = CHAR;\n",
            "ALTER SESSION SET NLS_DATE_FORMAT = 'YYYY-MM-DD';\n",
            "ALTER SESSION SET NLS_TIMESTAMP_FORMAT = 'YYYY-MM-DD\"T\"HH24:MI:SS';\n",
            .. statements.Select(statement => $"{statement};\n"),
            "COMMIT;\n",
            $"CREATE USER reader IDENTIFIED BY \"{ReaderPassword}\";\n",
            "GRANT CREATE SESSION TO reader;\n",
            "GRANT SELECT ANY TABLE ON SCHEMA nest TO reader;\n",
            "CREATE TRIGGER reader.sees_nest AFTER LOGON ON reader.SCHEMA\n",
            "BEGIN EXECUTE IMMEDIATE 'ALTER SESSION SET CURRENT_SCHEMA = nest'; END;\n",
            "/\n",
            "EXIT\n",
        ]);
    }

    /// <inheritdoc/>
    protected override RunningDatabase Connect(Dataset dataset, string container, string port)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        string server = $"Data Source=127.0.0.1:{port}/{Service}";
        Dictionary<string, string> parts = new(ListParts(dataset, port)) { ["database"] = Service };
        return new RunningDatabase(
            $"{Name}/{dataset.Name}",
            container,
            $"{server};User Id=reader;Password={ReaderPassword}",
            $"{server};User Id=nest;Password={AdminPassword}",
            parts);
    }

    /// <inheritdoc/>
    protected override IReadOnlyList<string> AskArguments(Dataset dataset, string container, string sql) =>
    [
        container, "sh", "-c",
        $"printf 'WHENEVER SQLERROR EXIT FAILURE\\nSET HEADING OFF FEEDBACK OFF PAGESIZE 0 LINESIZE 32767 TRIMOUT ON\\n%s;\\nEXIT\\n' \"$1\" | NLS_LANG=.AL32UTF8 sqlplus -S -L reader/{ReaderPassword}@//localhost/{Service}",
        "sh", sql,
    ];

    /// <inheritdoc/>
    public override CatalogQueries Catalog { get; } = new(
        """
        SELECT '', TABLE_NAME, COLUMN_NAME, CASE
            WHEN DATA_TYPE = 'VARCHAR2' THEN 'VARCHAR2(' || CHAR_LENGTH || ')'
            WHEN DATA_TYPE = 'NUMBER' THEN 'NUMBER(' || DATA_PRECISION || CASE WHEN DATA_SCALE > 0 THEN ',' || DATA_SCALE END || ')'
            ELSE DATA_TYPE END, CASE WHEN NULLABLE = 'Y' THEN 1 ELSE 0 END
        FROM ALL_TAB_COLUMNS WHERE OWNER = 'NEST' ORDER BY TABLE_NAME, COLUMN_ID
        """,
        """
        SELECT '', c.TABLE_NAME, k.COLUMN_NAME FROM ALL_CONSTRAINTS c
        JOIN ALL_CONS_COLUMNS k ON k.OWNER = c.OWNER AND k.CONSTRAINT_NAME = c.CONSTRAINT_NAME
        WHERE c.OWNER = 'NEST' AND c.CONSTRAINT_TYPE = 'P' ORDER BY c.TABLE_NAME, k.POSITION
        """,
        """
        SELECT '', c.TABLE_NAME, c.CONSTRAINT_NAME, k.COLUMN_NAME, '', o.TABLE_NAME, o.COLUMN_NAME FROM ALL_CONSTRAINTS c
        JOIN ALL_CONS_COLUMNS k ON k.OWNER = c.OWNER AND k.CONSTRAINT_NAME = c.CONSTRAINT_NAME
        JOIN ALL_CONS_COLUMNS o ON o.OWNER = c.R_OWNER AND o.CONSTRAINT_NAME = c.R_CONSTRAINT_NAME AND o.POSITION = k.POSITION
        WHERE c.OWNER = 'NEST' AND c.CONSTRAINT_TYPE = 'R' ORDER BY c.TABLE_NAME, c.CONSTRAINT_NAME, k.POSITION
        """);

    /// <inheritdoc/>
    public override string CatalogType(string type) => CatalogTypes.Fill(new Dictionary<string, string> { ["int"] = "NUMBER(10)", ["bool"] = "BOOLEAN", ["date"] = "DATE", ["datetime"] = "TIMESTAMP(0)", ["text"] = "VARCHAR2{0}", ["decimal"] = "NUMBER{0}" }, type);

    /// <inheritdoc/>
    public override DbConnection CreateConnection(string connectionString) => new OracleConnection(connectionString);
}
