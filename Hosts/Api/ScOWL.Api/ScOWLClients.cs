using ScOWL.Composition;

namespace ScOWL.Api;

/// <summary>Creates <see cref="ScOWLClient"/> instances.</summary>
public static class ScOWLClients
{
    /// <summary>Creates a client that runs every ScOWL command.</summary>
    /// <returns>The client.</returns>
    public static ScOWLClient CreateDefault() => new(CommandCatalogue.All);
}
