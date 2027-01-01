using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Odbc;

namespace ScOWL.Databases.SqlServer;

/// <summary>Microsoft SQL Server 2012 or later, through its ODBC driver.</summary>
public sealed class SqlServerProvider : IDatabaseProvider
{
    private static readonly string[] Drivers = ["ODBC Driver 18 for SQL Server", "ODBC Driver 17 for SQL Server"];

    /// <inheritdoc/>
    public string Name => "sqlserver";

    /// <inheritdoc/>
    public string Description => "Microsoft SQL Server 2012 or later. Needs Microsoft's ODBC Driver 17 or 18 for SQL Server";

    /// <inheritdoc/>
    public DatabaseCapabilities Capabilities => DatabaseCapabilities.Read;

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation) => Open(connectionInformation, CancellationToken.None);

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connectionInformation);
        string connectionString = CompleteConnectionString(connectionInformation, OdbcConnection.ReadDriverNames);
        return new SqlServerSession(OdbcConnection.Open(connectionString, isReadOnly: true, hasLongRealNumbers: false, cancellationToken));
    }

    internal static string CompleteConnectionString(string connectionInformation, Func<IReadOnlyList<string>> readDriverNames)
    {
        bool namesADriver = connectionInformation
            .Split(';')
            .Any(part => part.Split('=')[0].Trim().Equals("Driver", StringComparison.OrdinalIgnoreCase));
        if (namesADriver)
        {
            return connectionInformation;
        }

        string? driver = Drivers.Intersect(readDriverNames()).FirstOrDefault();
        return driver is null
            ? throw new DatabaseException($"No ODBC driver for SQL Server was found. Install Microsoft's {Drivers[0]}.")
            : $"Driver={{{driver}}};{connectionInformation}";
    }
}
