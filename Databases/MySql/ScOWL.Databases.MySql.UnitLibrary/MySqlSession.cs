using System.Globalization;
using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.MySql;

/// <summary>An open connection that the server itself keeps from changing anything.</summary>
internal sealed class MySqlSession(MySqlConnection connection, string database, Func<ColumnTypes, SqlDialect> createDialect) : IDatabaseSession
{
    // To MySQL, a schema is a database. Another one on the same server can hold tables with the same names.
    // A server can hold many databases, so only the connection's own and those that are named are read.
    private const string ColumnsQuery = """
        SELECT TABLE_SCHEMA, TABLE_NAME, COLUMN_NAME, CAST(COLUMN_TYPE AS CHAR)
        FROM INFORMATION_SCHEMA.COLUMNS
        WHERE TABLE_SCHEMA = DATABASE(){0}
        ORDER BY TABLE_SCHEMA, TABLE_NAME, ORDINAL_POSITION
        """;

    private const string PrimaryKeysQuery = """
        SELECT TABLE_SCHEMA, TABLE_NAME, COLUMN_NAME
        FROM INFORMATION_SCHEMA.KEY_COLUMN_USAGE
        WHERE TABLE_SCHEMA = DATABASE() AND CONSTRAINT_NAME = 'PRIMARY'
        ORDER BY TABLE_NAME, ORDINAL_POSITION
        """;

    private const string ForeignKeysQuery = """
        SELECT TABLE_SCHEMA, TABLE_NAME, CONSTRAINT_NAME, COLUMN_NAME, REFERENCED_TABLE_SCHEMA, REFERENCED_TABLE_NAME, REFERENCED_COLUMN_NAME
        FROM INFORMATION_SCHEMA.KEY_COLUMN_USAGE
        WHERE TABLE_SCHEMA = DATABASE() AND REFERENCED_TABLE_NAME IS NOT NULL
        ORDER BY TABLE_NAME, CONSTRAINT_NAME, ORDINAL_POSITION
        """;

    // Of every database, so that a table in another one is not taken for a name with a dot in this one.
    private const string TablesQuery = "SELECT TABLE_SCHEMA, TABLE_NAME FROM INFORMATION_SCHEMA.TABLES";

    // The other databases whose types are known.
    private readonly HashSet<string> _typed = new(StringComparer.Ordinal);
    private DatabaseColumn[]? _columns;
    private NameResolver? _names;
    private ColumnTypes? _types;

    public IReadOnlyList<DatabaseColumn> ReadColumns() => _columns ??= QueryColumns([]);

    public IReadOnlyList<DatabaseColumn> ReadColumns(IEnumerable<TableName> named)
    {
        string[] others = [.. OtherDatabases(named)];
        return others.Length == 0 ? ReadColumns() : QueryColumns(others);
    }

    public bool HoldsTexts(TableName table, string column)
    {
        TableName resolved = Names.Resolve(table);
        return TypesFor([resolved]).Find(resolved, column) == ColumnType.Text;
    }

    public DatabaseKeys ReadKeys() =>
        KeyRows.Read(connection.Query(PrimaryKeysQuery, [], CancellationToken.None), connection.Query(ForeignKeysQuery, [], CancellationToken.None));

    private NameResolver Names => _names ??= new NameResolver(cancellation => connection.Query(TablesQuery, [], cancellation)
        .Select(row => new TableName((string)row[0]!, (string)row[1]!))
        .Select(table => (table, string.Equals(table.Schema, database, StringComparison.OrdinalIgnoreCase)))
        .ToArray());

    public DatabaseStatement Explain(RelationalQuery query)
    {
        query = Names.Resolve(query);
        SqlStatement statement = Write(query, TypesFor(query.Blocks.SelectMany(TablesOf)));
        return new(statement.Text, statement.Parameters);
    }

    public IEnumerable<IReadOnlyList<object?>> Run(RelationalQuery query, CancellationToken cancellationToken)
    {
        query = Names.Resolve(query, cancellationToken);
        ColumnTypes types = TypesFor(query.Blocks.SelectMany(TablesOf));
        SqlStatement statement = Write(query, types);
        ColumnType[] wanted = [.. query.Projection.Select(output => TypeOf(output, query, types))];
        return connection.Query(statement.Text, statement.Parameters, cancellationToken)
            .Select(row => row.Zip(wanted, Convert).ToArray());
    }

    private SqlStatement Write(RelationalQuery query, ColumnTypes types) => SqlQueryWriter.Write(query, createDialect(types));

    public void Dispose() => connection.Dispose();

    // The database that the connection names is read without being named.
    private IEnumerable<string> OtherDatabases(IEnumerable<TableName> tables) => tables
        .Select(table => table.Schema)
        .OfType<string>()
        .Where(schema => schema != database)
        .Distinct(StringComparer.Ordinal);

    // The names go to the server as values, never as a part of the SQL.
    private DatabaseColumn[] QueryColumns(string[] others)
    {
        string condition = others.Length == 0
            ? string.Empty
            : $" OR TABLE_SCHEMA IN ({string.Join(", ", others.Select(_ => "?"))})";
        return connection.Query(string.Format(CultureInfo.InvariantCulture, ColumnsQuery, condition), others, CancellationToken.None)
            .Select(row => new DatabaseColumn(new TableName((string)row[0]!, (string)row[1]!), (string)row[2]!, (string)row[3]!))
            .ToArray();
    }

    // Without the types of a table's columns, 'a' would find the IRI of "A", so a query reads those of every database it names.
    private ColumnTypes TypesFor(IEnumerable<TableName> tables)
    {
        string[] unread = [.. OtherDatabases(tables).Where(other => !_typed.Contains(other))];
        if (_types is null || unread.Length > 0)
        {
            _typed.UnionWith(unread);
            _types = new ColumnTypes(_typed.Count == 0 ? ReadColumns() : QueryColumns([.. _typed]), database);
        }

        return _types;
    }

    // A column of a condition or of a slot belongs to one of these tables.
    private static IEnumerable<TableName> TablesOf(SelectBlock block) => block.Tables
        .SelectMany(use => use.Query is null ? [use.Table] : use.Query.Blocks.SelectMany(TablesOf))
        .Concat(block.Conditions.SelectMany(TablesOf))
        .Concat(block.Slots.OfType<EmptySlot>().Select(empty => empty.Table));

    private static IEnumerable<TableName> TablesOf(Condition condition) => condition switch
    {
        NoneExist none => none.Tables.Select(use => use.Table).Concat(none.Conditions.SelectMany(TablesOf)),
        AllOf all => all.Conditions.SelectMany(TablesOf),
        AnyOf any => any.Conditions.SelectMany(TablesOf),
        Not not => TablesOf(not.Condition),
        _ => [],
    };

    // MySQL makes a decimal of the sum of whole numbers, and rounds a decimal to a whole number. The question knows better.
    private static ColumnType TypeOf(Output output, RelationalQuery query, ColumnTypes types)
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
            return ColumnType.WholeNumber;
        }

        ColumnType type = query.Blocks[0].Slots[slot.Value] switch
        {
            NumberSlot { Number.Kind: NumberKind kind } => TypeOf(kind),
            EmptyNumberSlot { Kind: NumberKind kind } => TypeOf(kind),
            _ when query.InnerOf(slot.Value) is (RelationalQuery inner, Output found) => TypeOf(found, inner, types),
            _ when query.ColumnOf(slot.Value) is (TableName table, string column) => types.Find(table, column) switch
            {
                // These arrive as what they are: a decimal, or a double.
                ColumnType.Number => ColumnType.Other,
                ColumnType found => found,
            },
            _ => ColumnType.Other,
        };
        bool isAverage = output is AggregateOutput { Function: AggregateFunction.Average };
        return isAverage && type == ColumnType.WholeNumber ? ColumnType.Number : type;
    }

    private static ColumnType TypeOf(NumberKind kind) => kind switch
    {
        NumberKind.Whole => ColumnType.WholeNumber,
        NumberKind.Exact => ColumnType.Number,
        _ => ColumnType.Other,
    };

    private static object? Convert(object? value, ColumnType wanted) => (wanted, value) switch
    {
        (ColumnType.WholeNumber, decimal number) when decimal.Truncate(number) == number && number is >= long.MinValue and <= long.MaxValue => (long)number,
        (ColumnType.Number, long number) => (decimal)number,
        (ColumnType.Number, double number) when Math.Abs(number) < (double)decimal.MaxValue => (decimal)number,
        (ColumnType.Truth, long number) => number != 0,
        _ => value,
    };
}
