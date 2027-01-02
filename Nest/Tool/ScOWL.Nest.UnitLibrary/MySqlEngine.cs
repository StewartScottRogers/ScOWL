namespace ScOWL.Nest;

/// <summary>MySQL in a container.</summary>
/// <param name="repository">Where the Dockerfile is.</param>
/// <param name="storage">Where downloads go.</param>
/// <param name="description">What engine.json says.</param>
public sealed class MySqlEngine(NestRepository repository, NestStorage storage, EngineDescription description) : MySqlFamilyEngine(repository, storage, description)
{
    /// <inheritdoc/>
    public override string Name => "mysql";

    /// <inheritdoc/>
    protected override string Client => "mysql";

    // MySQL reads files only from the folder it is told of. Only the server that runs during the build is told.
    /// <inheritdoc/>
    protected override string AllowCopy(string script)
    {
        ArgumentNullException.ThrowIfNull(script);
        return script.Replace("--skip-networking", "--skip-networking --secure-file-priv=/nest", StringComparison.Ordinal);
    }

    /// <inheritdoc/>
    protected override IReadOnlyList<string> ServerCommand => ["mysqld", "--datadir=/nest-data"];
}
