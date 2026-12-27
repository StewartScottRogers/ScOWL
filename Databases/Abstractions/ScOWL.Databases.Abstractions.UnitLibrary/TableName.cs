namespace ScOWL.Databases.Abstractions;

/// <summary>The name of a table or view.</summary>
/// <param name="Schema">Its schema, or null for the connection's own.</param>
/// <param name="Name">Its name.</param>
public sealed record TableName(string? Schema, string Name)
{
    /// <inheritdoc/>
    public override string ToString() => Schema is null ? Name : $"{Schema}.{Name}";
}
