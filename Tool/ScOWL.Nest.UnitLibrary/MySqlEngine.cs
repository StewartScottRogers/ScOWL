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

    /// <inheritdoc/>
    protected override IReadOnlyList<string> ServerCommand => ["mysqld", "--datadir=/nest-data"];
}
