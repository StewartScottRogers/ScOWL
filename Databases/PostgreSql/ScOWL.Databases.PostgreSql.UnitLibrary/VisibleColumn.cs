using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.PostgreSql;

/// <summary>A column that this user may read.</summary>
/// <param name="Column">The column.</param>
/// <param name="NeedsNoSchema">Whether PostgreSQL finds its table without the name of the schema.</param>
internal sealed record VisibleColumn(DatabaseColumn Column, bool NeedsNoSchema);
