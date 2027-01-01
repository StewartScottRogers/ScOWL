using ScOWL.Command.Abstractions;
using ScOWL.Databases.Abstractions;
using ScOWL.Foundation;
using ScOWL.Mapping;
using ScOWL.Rdf;

namespace ScOWL.Commands;

/// <summary><c>scowl coverage</c>: lists the tables and columns of a database that the ontology leaves out.</summary>
/// <param name="readers">The formats it can read.</param>
/// <param name="files">Where it reads files from.</param>
/// <param name="providers">The databases it can connect to.</param>
/// <param name="readVariable">Reads an environment variable.</param>
public sealed class CoverageCommand(
    IReadOnlyList<IRdfReader> readers,
    IFileSource files,
    IReadOnlyList<IDatabaseProvider> providers,
    Func<string, string?> readVariable) : OntologyCommand(readers, files)
{
    /// <inheritdoc/>
    public override string Name => "coverage";

    /// <inheritdoc/>
    public override string Summary => "List the tables and columns that the ontology leaves out: coverage [table] --ontology <file or folder>... --database <kind> --connection <information>";

    /// <inheritdoc/>
    protected override int RunOnOntology(ScOWLInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        CommandOptions options = CommandOptions.Parse(invocation.Arguments, OntologyOption, DatabaseOptions.DatabaseOption, DatabaseOptions.ConnectionOption);
        if (options.Others.Count > 1)
        {
            throw new UsageException($"unexpected argument '{options.Others[1]}'.");
        }

        (_, DatabaseMapping mapping) = Load(options.All(OntologyOption), invocation.Error);
        using IDatabaseSession session = DatabaseOptions.Open(options, providers, readVariable, invocation.Cancellation);
        HashSet<TableName> own = [.. session.ReadColumns().Select(column => column.Table)];
        IReadOnlyList<DatabaseColumn> existing = session.ReadColumns(mapping.Tables.Select(map => map.Table));
        IGrouping<TableName, DatabaseColumn>[] tables =
        [
            .. Choose(existing.GroupBy(column => column.Table), options.Others.FirstOrDefault())
                .OrderBy(table => table.Key.ToString(), StringComparer.OrdinalIgnoreCase),
        ];

        ILookup<string, (TableName Table, string Column)> used = mapping.UsedColumns()
            .Select(link => (Table: LinkedNames.Find(existing, link.Table, own), link.Column))
            .ToLookup(link => link.Column, StringComparer.OrdinalIgnoreCase);
        TableName[] linked = [.. mapping.Tables.Select(map => LinkedNames.Find(existing, map.Table, own))];
        int columnCount = 0;
        int linkedColumnCount = 0;
        int linkedTableCount = 0;
        foreach (IGrouping<TableName, DatabaseColumn> table in tables)
        {
            DatabaseColumn[] columns = [.. table];
            columnCount += columns.Length;
            if (!linked.Any(name => LinkedNames.IsSame(table.Key, name, own)))
            {
                invocation.Output.WriteLine($"Table not linked: {table.Key} ({Count(columns.Length)})");
                continue;
            }

            string[] left = [.. columns.Where(column => !used[column.Name].Any(link => LinkedNames.IsSame(column, link, own))).Select(column => column.Name)];
            linkedTableCount++;
            linkedColumnCount += columns.Length - left.Length;
            if (left.Length > 0)
            {
                invocation.Output.WriteLine($"Not linked in {table.Key}: {string.Join(", ", left)}");
            }
        }

        invocation.Output.WriteLine($"{linkedColumnCount} of {Count(columnCount)} linked, in {linkedTableCount} of {tables.Length} table{(tables.Length == 1 ? string.Empty : "s")}.");
        return ScOWLExitCodes.Success;
    }

    private static IEnumerable<IGrouping<TableName, DatabaseColumn>> Choose(IEnumerable<IGrouping<TableName, DatabaseColumn>> tables, string? name)
    {
        if (name is null)
        {
            return tables;
        }

        IGrouping<TableName, DatabaseColumn>[] chosen = [.. tables.Where(table => IsCalled(table.Key, name))];
        return chosen.Length > 0 ? chosen : throw new ScOWLException($"The database has no table or view called {name}.");
    }

    private static bool IsCalled(TableName table, string name) =>
        name.Equals(table.Name, StringComparison.OrdinalIgnoreCase) || name.Equals(table.ToString(), StringComparison.OrdinalIgnoreCase);

    private static string Count(int columns) => columns == 1 ? "1 column" : $"{columns} columns";
}
