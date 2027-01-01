using System.Data.Common;
using Oracle.ManagedDataAccess.Client;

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
    public override bool EmptyIsMissing => true;

    // SQL*Plus loads no file, but the server reads one beside it as a table of texts. A row ends with a character
    // that no value holds, because a value may hold the end of a line.
    /// <inheritdoc/>
    protected override string WriteCopy(DatasetTable table, string file)
    {
        ArgumentNullException.ThrowIfNull(table);
        string fields = string.Join(",\n", table.Columns.Select((_, number) => $"f{number}"));
        string columns = string.Join(",\n", table.Columns.Select((column, number) => $"f{number} {(column.Type == "longtext" ? "CLOB" : "VARCHAR2(4000)")}"));
        string sizes = string.Join(",\n", table.Columns.Select((column, number) => $"f{number} CHAR({(column.Type == "longtext" ? 10000000 : 4000)})"));
        return string.Join(";\n",
        [
            $"CREATE OR REPLACE DIRECTORY nest_files AS '{Path.GetDirectoryName(file)!.Replace('\\', '/')}'",
            "GRANT READ ON DIRECTORY nest_files TO nest",
            $"CREATE TABLE nest_rows (\n{columns})\nORGANIZATION EXTERNAL (TYPE ORACLE_LOADER DEFAULT DIRECTORY nest_files\n"
                + "ACCESS PARAMETERS (RECORDS DELIMITED BY 0X'1E0A' CHARACTERSET AL32UTF8 STRING SIZES ARE IN CHARACTERS\n"
                + "READSIZE 41943040 NOBADFILE NOLOGFILE NODISCARDFILE\n"
                + $"FIELDS TERMINATED BY ',' OPTIONALLY ENCLOSED BY '\"' NOTRIM MISSING FIELD VALUES ARE NULL (\n{sizes}))\n"
                + $"LOCATION ('{Path.GetFileName(file)}')) REJECT LIMIT 0",
            $"INSERT /*+ APPEND */ INTO {QuoteTable(table.Name)}\nSELECT {string.Join(",\n", fields.Split(",\n").Select((field, number) => Converted(field, table.Columns[number].Type)))}\nFROM nest_rows",
            "COMMIT",
            "DROP TABLE nest_rows",
        ]);
    }

    private static string Converted(string field, string type) => type switch
    {
        "date" => $"TO_DATE({field}, 'YYYY-MM-DD')",
        "moment" or "datetime" => $"TO_TIMESTAMP({field}, 'YYYY-MM-DD HH24:MI:SS.FF6')",
        "bool" => $"TO_BOOLEAN({field})",
        // An empty field makes an empty long text, which is not a missing value.
        "longtext" => $"CASE WHEN DBMS_LOB.GETLENGTH({field}) > 0 THEN {field} END",
        _ => field,
    };

    /// <inheritdoc/>
    protected override void WriteExportRow(TextWriter csv, DatasetTable table, IReadOnlyList<string?> row)
    {
        ArgumentNullException.ThrowIfNull(csv);
        using StringWriter line = new();
        RowFiles.Write(line, row);
        csv.Write($"{line.ToString().TrimEnd('\n')}\u001E\n");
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
    public override string CatalogType(string type) => CatalogTypes.Fill(new Dictionary<string, string> { ["int"] = "NUMBER(10)", ["bigint"] = "NUMBER(19)", ["moment"] = "TIMESTAMP(6)", ["longtext"] = "CLOB", ["bool"] = "BOOLEAN", ["date"] = "DATE", ["datetime"] = "TIMESTAMP(0)", ["text"] = "VARCHAR2{0}", ["decimal"] = "NUMBER{0}" }, type);

    /// <inheritdoc/>
    public override DbConnection CreateConnection(string connectionString) => new OracleConnection(connectionString);
}
