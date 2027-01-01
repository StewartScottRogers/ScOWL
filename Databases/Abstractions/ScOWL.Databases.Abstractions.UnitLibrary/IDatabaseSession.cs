namespace ScOWL.Databases.Abstractions;

/// <summary>One open connection. It can only read. Use it from one thread at a time.</summary>
public interface IDatabaseSession : IDisposable
{
    /// <summary>Reads the columns of every table and view.</summary>
    /// <returns>The columns.</returns>
    IReadOnlyList<DatabaseColumn> ReadColumns();

    /// <summary>
    /// Reads the columns of <see cref="ReadColumns()"/>, and also those of the other places that hold tables named here,
    /// where that method does not look by itself. To MySQL and MariaDB, these are other databases.
    /// </summary>
    /// <param name="named">The tables that a mapping names.</param>
    /// <returns>The columns.</returns>
    IReadOnlyList<DatabaseColumn> ReadColumns(IEnumerable<TableName> named) => ReadColumns();

    /// <summary>
    /// Tells whether a column holds texts, which the database compares and sorts letter by letter, so that 100 comes before
    /// 60. It finds the column as a query would. A column that it does not find holds none.
    /// </summary>
    /// <param name="table">The table, as a mapping names it.</param>
    /// <param name="column">The column, as a mapping names it.</param>
    /// <returns>Whether it does.</returns>
    bool HoldsTexts(TableName table, string column);

    /// <summary>Reads the primary keys and foreign keys of every table.</summary>
    /// <returns>The keys.</returns>
    DatabaseKeys ReadKeys();

    /// <summary>Writes the SQL of a query without running it. It may read the names and types of the columns.</summary>
    /// <param name="query">The query.</param>
    /// <returns>Exactly what <see cref="Run"/> sends.</returns>
    /// <exception cref="DatabaseException">The query is too large for the database.</exception>
    DatabaseStatement Explain(RelationalQuery query);

    /// <summary>Runs a query and hands over its rows one at a time, without holding them all in memory.</summary>
    /// <param name="query">The query.</param>
    /// <param name="cancellationToken">Stops the query, also while the database is still looking for the next row.</param>
    /// <returns>
    /// The rows. A value is null, <see cref="string"/>, <see cref="long"/>, <see cref="decimal"/>, <see cref="double"/>,
    /// <see cref="bool"/>, <see cref="DateOnly"/>, <see cref="DateTime"/>, <see cref="DateTimeOffset"/> or an array of
    /// <see cref="byte"/>. A moment in UTC can be a <see cref="DateTime"/> of that kind. One of no known zone has no kind.
    /// </returns>
    /// <exception cref="DatabaseException">The database refused the query.</exception>
    /// <exception cref="OperationCanceledException">The query was cancelled. The session can run another one, unless the database could not be told to stop, or did not. Then the session is lost, and the database may go on with the query.</exception>
    IEnumerable<IReadOnlyList<object?>> Run(RelationalQuery query, CancellationToken cancellationToken);
}
