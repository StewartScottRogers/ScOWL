using ScOWL.Databases.Abstractions;
using ScOWL.Databases.DuckDb;
using ScOWL.Databases.Firebird;
using ScOWL.Databases.MySql;
using ScOWL.Databases.Oracle;
using ScOWL.Databases.PostgreSql;
using ScOWL.Databases.Sqlite;
using ScOWL.Databases.SqlServer;

namespace ScOWL.Composition;

/// <summary>Every kind of database. One line for each, so that people and agents who each add one never conflict.</summary>
public static class DatabaseCatalogue
{
    /// <summary>Gets every kind of database.</summary>
    public static IReadOnlyList<IDatabaseProvider> All { get; } =
    [
        new SqlServerProvider(),
        new SqliteProvider(),
        new PostgreSqlProvider(),
        new MySqlProvider(),
        new MariaDbProvider(),
        new OracleProvider(),
        new FirebirdProvider(),
        new DuckDbProvider(),
    ];
}
