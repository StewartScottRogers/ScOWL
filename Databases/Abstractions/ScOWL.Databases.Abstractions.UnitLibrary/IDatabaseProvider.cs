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
}
