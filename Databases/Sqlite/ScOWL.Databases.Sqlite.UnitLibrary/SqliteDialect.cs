using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.Sqlite;

/// <summary>What SQLite writes in its own way.</summary>
internal sealed class SqliteDialect(ColumnKinds kinds) : SqlDialect
{
    public override string QuoteIdentifier(string identifier) =>
        $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    // To SQLite, 2025-01-02 03:04:05 and 2025-01-02T03:04:05 are two different texts.
    public override (string Left, string Right) WriteSides(ComparedSide left, ComparisonOperator comparison, ComparedSide right)
    {
        bool areMoments = (left.Column ?? right.Column) is (TableName table, string column) && kinds.Find(table, column) == ColumnKind.Moment;
        return areMoments ? (WriteMoment(left.Sql), WriteMoment(right.Sql)) : (left.Sql, right.Sql);
    }

    public override string WriteRowCount() => "COUNT(*)";

    public override string WriteAggregate(AggregateFunction function, string column, bool isDistinct)
    {
        string distinct = isDistinct ? "DISTINCT " : string.Empty;
        return function switch
        {
            AggregateFunction.Count => $"COUNT({distinct}{column})",
            AggregateFunction.Sum => $"SUM({distinct}{column})",
            AggregateFunction.Average => $"AVG({distinct}{column})",
            AggregateFunction.Minimum => $"MIN({column})",
            AggregateFunction.Maximum => $"MAX({column})",
            _ => throw new NotSupportedException($"Unknown calculation {function}."),
        };
    }

    private static string WriteMoment(string sql) => $"strftime('%Y-%m-%d %H:%M:%f', {sql})";

    // SQLite wants a limit before it takes an offset, and -1 means none.
    public override string WritePaging(long offset, long? limit) => $"LIMIT {limit ?? -1} OFFSET {offset}";
}
