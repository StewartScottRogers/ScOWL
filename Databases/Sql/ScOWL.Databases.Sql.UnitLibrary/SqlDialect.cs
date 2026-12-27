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
    /// Writes both sides of a comparison so that equal values are written in one way. Many databases do this by
    /// themselves.
    /// </summary>
    /// <param name="left">The left side.</param>
    /// <param name="comparison">How they are compared.</param>
    /// <param name="right">The right side.</param>
    /// <returns>The SQL of each side.</returns>
    public virtual (string Left, string Right) WriteSides(ComparedSide left, ComparisonOperator comparison, ComparedSide right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return (left.Sql, right.Sql);
    }

    /// <summary>Writes the place of a value that is sent beside the SQL.</summary>
    /// <param name="number">Which value it is, from 1.</param>
    /// <param name="value">The value. It must not become part of the SQL.</param>
    /// <returns>The SQL.</returns>
    public virtual string WriteParameter(int number, object value) => "?";

    /// <summary>Writes the direction to sort in. Null is smaller than every value.</summary>
    /// <param name="isDescending">Whether the largest comes first.</param>
    /// <returns>The SQL to put after what is sorted by, starting with a space unless it is empty.</returns>
    public virtual string WriteDirection(bool isDescending) => isDescending ? " DESC" : string.Empty;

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
