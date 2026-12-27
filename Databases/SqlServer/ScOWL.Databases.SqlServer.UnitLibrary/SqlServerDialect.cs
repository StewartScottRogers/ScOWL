using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.SqlServer;

/// <summary>What SQL Server writes in its own way.</summary>
public sealed class SqlServerDialect : SqlDialect
{
    /// <inheritdoc/>
    public override string QuoteIdentifier(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        return $"[{identifier.Replace("]", "]]", StringComparison.Ordinal)}]";
    }

    /// <inheritdoc/>
    public override string WriteRowCount() => "COUNT_BIG(*)";

    /// <inheritdoc/>
    public override string WriteAggregate(AggregateFunction function, string column, bool isDistinct)
    {
        string distinct = isDistinct ? "DISTINCT " : string.Empty;
        return function switch
        {
            AggregateFunction.Count => $"COUNT_BIG({distinct}{column})",

            // The sum of an int column is an int too, which overflows. Adding a bigint 0 widens it and leaves other types as they are.
            AggregateFunction.Sum => $"SUM({distinct}{column} + CAST(0 AS bigint))",

            // The average of an int column loses its fraction, unless the values are made decimal first.
            AggregateFunction.Average => $"AVG({distinct}{column} * 1.0)",
            AggregateFunction.Minimum => $"MIN({column})",
            AggregateFunction.Maximum => $"MAX({column})",
            _ => throw new NotSupportedException($"Unknown calculation {function}."),
        };
    }

    /// <inheritdoc/>
    public override string WritePaging(long offset, long? limit) => limit switch
    {
        null => $"OFFSET {offset} ROWS",

        // SQL Server refuses to fetch 0 rows, so skip more rows than any table has.
        0 => $"OFFSET {long.MaxValue} ROWS",
        _ => $"OFFSET {offset} ROWS FETCH NEXT {limit} ROWS ONLY",
    };
}
