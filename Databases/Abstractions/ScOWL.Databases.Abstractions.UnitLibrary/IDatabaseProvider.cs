namespace ScOWL.Databases.Abstractions;

/// <summary>
/// One kind of database. To support another, write one of these in a project of its own under
/// <c>Databases/</c> and add it to <c>DatabaseCatalogue</c>. A provider keeps no state between calls.
/// </summary>
public interface IDatabaseProvider
{
    /// <summary>Gets the name typed after <c>--database</c>, such as <c>sqlserver</c>.</summary>
    string Name { get; }

    /// <summary>Gets a one-line description.</summary>
    string Description { get; }

    /// <summary>Gets what the provider can do.</summary>
    DatabaseCapabilities Capabilities { get; }

    /// <summary>Connects for reading only.</summary>
    /// <param name="connectionInformation">What the provider needs to connect, in its own form.</param>
    /// <returns>The open session.</returns>
    /// <exception cref="DatabaseException">The connection failed.</exception>
    IDatabaseSession Open(string connectionInformation);

    /// <summary>
    /// Connects for reading only, as <see cref="Open(string)"/> does, and lets a cancellation stop the session: connecting,
    /// signing in, and what it reads of the tables. A cancelled session is of no more use. A provider that does not
    /// write this method can be cancelled only before it connects.
    /// </summary>
    /// <param name="connectionInformation">What the provider needs to connect, in its own form.</param>
    /// <param name="cancellationToken">Stops the session.</param>
    /// <returns>The open session.</returns>
    /// <exception cref="DatabaseException">The connection failed.</exception>
    /// <exception cref="OperationCanceledException">The session was cancelled. Its methods throw this too.</exception>
    IDatabaseSession Open(string connectionInformation, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Open(connectionInformation);
    }
}
