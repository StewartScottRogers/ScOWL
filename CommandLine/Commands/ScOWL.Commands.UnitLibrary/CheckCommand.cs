using ScOWL.Command.Abstractions;
using ScOWL.Databases.Abstractions;
using ScOWL.Mapping;
using ScOWL.Ontology;
using ScOWL.Query;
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

        (OntologyModel ontology, DatabaseMapping mapping) = Load(options.All(OntologyOption), invocation.Error);
        using IDatabaseSession session = DatabaseOptions.Open(options, providers, readVariable, invocation.Cancellation);
        HashSet<TableName> own = [.. session.ReadColumns().Select(column => column.Table)];
        IReadOnlyList<DatabaseColumn> existing = session.ReadColumns(mapping.Tables.Select(map => map.Table));

        (TableName Table, string Column)[] used = mapping.UsedColumns().ToArray();
        (TableName Table, string Column)[] missing = used
            .Where(link => (LinkedNames.Find(existing, link.Table, own), link.Column) is var found && !existing.Any(column => LinkedNames.IsSame(column, found, own)))
            .ToArray();
        foreach ((TableName table, string column) in missing)
        {
            invocation.Output.WriteLine($"Missing: {table}, column {column}");
        }

        TableName[] missingTables = mapping.TablesWithoutUsedColumns().Where(table => !existing.Any(column => LinkedNames.IsSame(column.Table, LinkedNames.Find(existing, table, own), own))).ToArray();
        foreach (TableName table in missingTables)
        {
            invocation.Output.WriteLine($"Missing: {table}");
        }

        QuestionPlanner planner = new(ontology, mapping);
        (TableName Table, string Column)[] texts = planner.FindNumberColumns()
            .Where(link => session.HoldsTexts(link.Table, link.Column))
            .ToArray();
        foreach ((TableName table, string column) in texts)
        {
            invocation.Output.WriteLine($"Texts, not numbers: {table}, column {column}. A question cannot compare, sort or calculate with it.");
        }

        bool dateHoldsTime = options.All(DatabaseOptions.DatabaseOption).Contains("oracle", StringComparer.OrdinalIgnoreCase);
        int wrong = 0;
        foreach ((TableName table, string column, string datatype) in planner.FindDatatypeColumns())
        {
            TableName found = LinkedNames.Find(existing, table, own);
            DatabaseColumn? real = existing.FirstOrDefault(candidate => LinkedNames.IsSame(candidate, (found, column), own));
            if (real is not null && !texts.Contains((table, column)) && ColumnFit.IsWrong(real.DataType, datatype, dateHoldsTime))
            {
                wrong++;
                invocation.Output.WriteLine($"Wrong type: {table}, column {column} is {real.DataType}, but the mapping calls it {datatype}.");
            }
        }

        invocation.Output.WriteLine($"{used.Length - missing.Length} of {used.Length} linked columns are in the database.");
        return missing.Length + missingTables.Length + texts.Length + wrong == 0 ? ScOWLExitCodes.Success : ScOWLExitCodes.Failure;
    }
}
