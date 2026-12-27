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
    public override string WritePaging(long offset, long? limit) => limit switch
    {
        null => $"OFFSET {offset} ROWS",

        // SQL Server refuses to fetch 0 rows, so skip more rows than any table has.
        0 => $"OFFSET {long.MaxValue} ROWS",
        _ => $"OFFSET {offset} ROWS FETCH NEXT {limit} ROWS ONLY",
    };
}
