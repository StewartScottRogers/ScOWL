using ScOWL.Command.Abstractions;
using ScOWL.Databases.Abstractions;
using ScOWL.Mapping;
using ScOWL.Rdf;

namespace ScOWL.Commands;

/// <summary><c>scowl check</c>: compares the ontology's links with the tables that a database really has.</summary>
/// <param name="readers">The formats it can read.</param>
/// <param name="files">Where it reads files from.</param>
/// <param name="providers">The databases it can connect to.</param>
/// <param name="readVariable">Reads an environment variable.</param>
public sealed class CheckCommand(
    IReadOnlyList<IRdfReader> readers,
    IFileSource files,
    IReadOnlyList<IDatabaseProvider> providers,
    Func<string, string?> readVariable) : OntologyCommand(readers, files)
{
    /// <inheritdoc/>
    public override string Name => "check";

    /// <inheritdoc/>
    public override string Summary => "Compare the ontology with a database: check --ontology <file or folder>... --database <kind> --connection <information>";

    /// <inheritdoc/>
    protected override int RunOnOntology(ScOWLInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        CommandOptions options = CommandOptions.Parse(invocation.Arguments, OntologyOption, DatabaseOptions.DatabaseOption, DatabaseOptions.ConnectionOption);
        if (options.Others.Count > 0)
        {
            throw new UsageException($"unexpected argument '{options.Others[0]}'.");
        }

        (_, DatabaseMapping mapping) = Load(options.All(OntologyOption), invocation.Error);
        using IDatabaseSession session = DatabaseOptions.Open(options, providers, readVariable);
        IReadOnlyList<DatabaseColumn> existing = session.ReadColumns();

        (TableName Table, string Column)[] used = mapping.UsedColumns().ToArray();
        (TableName Table, string Column)[] missing = used.Where(link => !existing.Any(column => IsSame(column, link))).ToArray();
        foreach ((TableName table, string column) in missing)
        {
            invocation.Output.WriteLine($"Missing: {table}, column {column}");
        }

        TableName[] missingTables = mapping.TablesWithoutUsedColumns().Where(table => !existing.Any(column => IsSame(column.Table, table))).ToArray();
        foreach (TableName table in missingTables)
        {
            invocation.Output.WriteLine($"Missing: {table}");
        }

        invocation.Output.WriteLine($"{used.Length - missing.Length} of {used.Length} linked columns are in the database.");
        return missing.Length + missingTables.Length == 0 ? ScOWLExitCodes.Success : ScOWLExitCodes.Failure;
    }

    private static bool IsSame(DatabaseColumn column, (TableName Table, string Column) link) =>
        IsSame(column.Table, link.Table) && link.Column.Equals(column.Name, StringComparison.OrdinalIgnoreCase);

    private static bool IsSame(TableName existing, TableName linked)
    {
        const StringComparison Comparison = StringComparison.OrdinalIgnoreCase;
        bool isSameSchema = linked.Schema is null || linked.Schema.Equals(existing.Schema, Comparison);
        return isSameSchema && linked.Name.Equals(existing.Name, Comparison);
    }
}
