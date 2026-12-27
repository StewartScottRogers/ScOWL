namespace ScOWL.Databases.Sql;

/// <summary>What one SQL database writes in its own way.</summary>
public abstract class SqlDialect
{
    /// <summary>Quotes the name of a table or column, so that it can never be read as SQL.</summary>
    /// <param name="identifier">The name.</param>
    /// <returns>The quoted name.</returns>
    public abstract string QuoteIdentifier(string identifier);

    /// <summary>Writes the clause that skips rows and limits them. It follows an ORDER BY.</summary>
    /// <param name="offset">How many rows to skip.</param>
    /// <param name="limit">The most rows to return, or null for all of them.</param>
    /// <returns>The clause.</returns>
    public abstract string WritePaging(long offset, long? limit);
}
