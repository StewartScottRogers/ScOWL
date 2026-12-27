namespace ScOWL.Databases.Abstractions;

/// <summary>What a provider can do. Writing is planned: it will be an interface of its own beside <see cref="IDatabaseSession"/>.</summary>
[Flags]
public enum DatabaseCapabilities
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>It can answer questions.</summary>
    Read = 1,

    /// <summary>It can change data, when the user turns that on for a connection.</summary>
    Write = 2,
}
