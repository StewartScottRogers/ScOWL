using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sql;

/// <summary>What one SQL database writes in its own way.</summary>
public abstract class SqlDialect
{
    /// <summary>Quotes the name of a table or column, so that it can never be read as SQL.</summary>
    /// <param name="identifier">The name.</param>
    /// <returns>The quoted name.</returns>
    public abstract string QuoteIdentifier(string identifier);

    /// <summary>
    /// Writes both sides of a comparison with a column so that equal values are written in one way. Most databases
    /// do this by themselves, because their columns have strict types.
    /// </summary>
    /// <param name="table">The column's table.</param>
    /// <param name="column">The column.</param>
    /// <param name="sql">One side of the comparison, already written as SQL.</param>
    /// <returns>The SQL to compare.</returns>
    public virtual string WriteForComparison(TableName table, string column, string sql) => sql;

    /// <summary>Writes the count of all rows in a group, wide enough for any table.</summary>
    /// <returns>The SQL.</returns>
    public abstract string WriteRowCount();

    /// <summary>Writes a calculation over a group.</summary>
    /// <param name="function">The calculation. See <see cref="AggregateFunction"/> for what each must give.</param>
    /// <param name="column">The column, already written as SQL.</param>
    /// <param name="isDistinct">Whether equal values count once.</param>
    /// <returns>The SQL.</returns>
    public abstract string WriteAggregate(AggregateFunction function, string column, bool isDistinct);

    /// <summary>Writes the clause that skips rows and limits them. It follows an ORDER BY.</summary>
    /// <param name="offset">How many rows to skip.</param>
    /// <param name="limit">The most rows to return, or null for all of them.</param>
    /// <returns>The clause.</returns>
    public abstract string WritePaging(long offset, long? limit);
}
