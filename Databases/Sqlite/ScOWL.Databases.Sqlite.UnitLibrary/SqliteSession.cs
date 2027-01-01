using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.Sqlite;

/// <summary>An open SQLite file that SQLite itself keeps from being changed.</summary>
internal sealed class SqliteSession : IDatabaseSession
{
    // Names that begin with sqlite_ belong to SQLite itself.
    private const string ColumnsQuery = """
        SELECT t.name, c.name, c.type
        FROM sqlite_master AS t, pragma_table_info(t.name) AS c
        WHERE t.type IN ('table', 'view') AND substr(t.name, 1, 7) <> 'sqlite_'
        ORDER BY t.name, c.cid
        """;

    private const string PrimaryKeysQuery = """
        SELECT NULL, t.name, c.name
        FROM sqlite_master AS t, pragma_table_info(t.name) AS c
        WHERE t.type = 'table' AND c.pk > 0
        ORDER BY t.name, c.pk
        """;

    // SQLite keeps the names of a foreign key as they were written, and leaves out the columns that it points to when they are the primary key.
    private const string ForeignKeysQuery = """
        SELECT NULL, t.name, CAST(f.id AS TEXT), c.name, NULL, p.name, d.name
        FROM sqlite_master AS t, pragma_foreign_key_list(t.name) AS f, pragma_table_info(t.name) AS c, sqlite_master AS p, pragma_table_info(p.name) AS d
        WHERE t.type = 'table' AND p.type = 'table' AND p.name = f."table" COLLATE NOCASE AND c.name = f."from" COLLATE NOCASE
          AND CASE WHEN f."to" IS NULL THEN d.pk = f.seq + 1 ELSE d.name = f."to" COLLATE NOCASE END
        ORDER BY t.name, f.id, f.seq
        """;

    private readonly SqliteConnection _connection;
    private readonly DatabaseColumn[] _columns;
    private readonly ColumnKinds _kinds;
    private readonly NameResolver _names;

    internal SqliteSession(SqliteConnection connection)
    {
        _connection = connection;
        _columns = connection.Query(ColumnsQuery, [], CancellationToken.None)
            .Select(row => new DatabaseColumn(new TableName(null, (string)row[0]!), (string)row[1]!, (string)row[2]!))
            .ToArray();
        _kinds = new ColumnKinds(_columns);

        // The file is the schema main to SQLite, so that main.Thing is the table Thing.
        _names = new NameResolver(_ => _columns.Select(column => (column.Table with { Schema = "main" }, true)));
    }

    public IReadOnlyList<DatabaseColumn> ReadColumns() => _columns;

    public bool HoldsTexts(TableName table, string column) => _kinds.HoldsTexts(_names.Resolve(table), column);

    public DatabaseKeys ReadKeys() =>
        KeyRows.Read(_connection.Query(PrimaryKeysQuery, [], CancellationToken.None), _connection.Query(ForeignKeysQuery, [], CancellationToken.None));

    public DatabaseStatement Explain(RelationalQuery query)
    {
        SqlStatement statement = Write(_names.Resolve(query));
        _connection.RefuseTooLarge(statement.Text);
        return new(statement.Text, statement.Parameters);
    }

    public IEnumerable<IReadOnlyList<object?>> Run(RelationalQuery query, CancellationToken cancellationToken)
    {
        // The kinds of the values are those of the tables that the SQL reads, so both take the names from here.
        query = _names.Resolve(query, cancellationToken);
        SqlStatement statement = Write(query);
        ColumnKind[] kinds = query.Projection.Select(output => KindOf(output, query)).ToArray();
        return _connection.Query(statement.Text, statement.Parameters, cancellationToken)
            .Select(row => row.Zip(kinds, ColumnKinds.Convert).ToArray());
    }

    private SqlStatement Write(RelationalQuery query) => SqlQueryWriter.Write(query, new SqliteDialect(_kinds));

    public void Dispose() => _connection.Dispose();

    private static ColumnKind KindOf(NumberKind kind) => kind switch
    {
        NumberKind.Whole => ColumnKind.Whole,
        NumberKind.Exact => ColumnKind.Exact,
        _ => ColumnKind.AsStored,
    };

    private ColumnKind KindOf(Output output, RelationalQuery query)
    {
        int? slot = output switch
        {
            SlotOutput plain => plain.Slot,
            AggregateOutput { Function: not AggregateFunction.Count } aggregate => aggregate.Slot,
            _ => null,
        };
        // A count, which an average around an inner query must know to be a whole number.
        if (slot is null)
        {
            return ColumnKind.Whole;
        }

        ColumnKind kind = query.Blocks[0].Slots[slot.Value] switch
        {
            NumberSlot { Number.Kind: NumberKind number } => KindOf(number),
            EmptyNumberSlot { Kind: NumberKind number } => KindOf(number),
            _ when query.InnerOf(slot.Value) is (RelationalQuery inner, Output found) => KindOf(found, inner),
            _ => query.ColumnOf(slot.Value) is (TableName table, string column) ? _kinds.Find(table, column) : ColumnKind.AsStored,
        };
        bool isAverageOfWholeNumbers = kind == ColumnKind.Whole && output is AggregateOutput { Function: AggregateFunction.Average };
        return isAverageOfWholeNumbers ? ColumnKind.Exact : kind;
    }
}
