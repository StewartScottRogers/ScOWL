using System.Data.Common;
using Microsoft.Data.Sqlite;

namespace ScOWL.Nest;

/// <summary>SQLite.</summary>
/// <param name="storage">Where the files are.</param>
public sealed class SqliteEngine(NestStorage storage) : FileEngine(storage)
{
    /// <inheritdoc/>
    public override string Name => "sqlite";

    /// <inheritdoc/>
    protected override SqlDialect Dialect => SqlDialect.Sqlite;

    /// <inheritdoc/>
    protected override string ReadOnly => "Mode=ReadOnly";

    /// <inheritdoc/>
    protected override string Unpooled => ";Pooling=False";

    /// <inheritdoc/>
    protected override DbConnection Connect(string connectionString) => new SqliteConnection(connectionString);
}
