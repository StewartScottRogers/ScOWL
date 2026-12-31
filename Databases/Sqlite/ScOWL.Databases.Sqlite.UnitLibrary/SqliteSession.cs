using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.Sqlite;

/// <summary>An open SQLite file that SQLite itself keeps from being changed.</summary>
internal sealed class SqliteSession : IDatabaseSession
{
    private const string ColumnsQuery =
        "SELECT t.name, c.name, c.type FROM sqlite_master AS t, pragma_table_info(t.name) AS c WHERE t.type IN ('table', 'view') ORDER BY t.name, c.cid";

    private readonly SqliteConnection _connection;
    private readonly DatabaseColumn[] _columns;
    private readonly ColumnKinds _kinds;

    internal SqliteSession(SqliteConnection connection)
    {
        _connection = connection;
        _columns = connection.Query(ColumnsQuery, [], CancellationToken.None)
            .Select(row => new DatabaseColumn(new TableName(null, (string)row[0]!), (string)row[1]!, (string)row[2]!))
            .ToArray();
        _kinds = new ColumnKinds(_columns);
    }

    public IReadOnlyList<DatabaseColumn> ReadColumns() => _columns;

    public DatabaseStatement Explain(RelationalQuery query)
    {
        SqlStatement statement = Write(query);
        return new(statement.Text, statement.Parameters);
    }

    public IEnumerable<IReadOnlyList<object?>> Run(RelationalQuery query, CancellationToken cancellationToken)
    {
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
        if (slot is null)
        {
            return ColumnKind.AsStored;
        }

        ColumnKind kind = query.Blocks[0].Slots[slot.Value] switch
        {
            NumberSlot { Number.Kind: NumberKind number } => KindOf(number),
            EmptyNumberSlot { Kind: NumberKind number } => KindOf(number),
            _ => query.ColumnOf(slot.Value) is (TableName table, string column) ? _kinds.Find(table, column) : ColumnKind.AsStored,
        };
        bool isAverageOfWholeNumbers = kind == ColumnKind.Whole && output is AggregateOutput { Function: AggregateFunction.Average };
        return isAverageOfWholeNumbers ? ColumnKind.Exact : kind;
    }
}
