namespace ScOWL.Nest;

/// <summary>MariaDB in a container.</summary>
/// <param name="repository">Where the Dockerfile is.</param>
/// <param name="storage">Where downloads go.</param>
/// <param name="description">What engine.json says.</param>
public sealed class MariaDbEngine(NestRepository repository, NestStorage storage, EngineDescription description) : MySqlFamilyEngine(repository, storage, description)
{
    /// <inheritdoc/>
    public override string Name => "mariadb";

    /// <inheritdoc/>
    protected override string Client => "mariadb";

    /// <inheritdoc/>
    protected override IReadOnlyList<string> ServerCommand => ["mariadbd", "--datadir=/nest-data"];
}
