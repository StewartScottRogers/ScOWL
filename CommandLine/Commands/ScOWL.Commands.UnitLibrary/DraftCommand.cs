using ScOWL.Command.Abstractions;
using ScOWL.Databases.Abstractions;
using ScOWL.Mapping;

namespace ScOWL.Commands;

/// <summary><c>scowl draft</c>: writes a first ontology for a database, for a person to correct.</summary>
/// <param name="providers">The databases it can connect to.</param>
/// <param name="readVariable">Reads an environment variable.</param>
public sealed class DraftCommand(IReadOnlyList<IDatabaseProvider> providers, Func<string, string?> readVariable) : ReportingCommand
{
    private const string BaseOption = "--base";
    private const string UsualBase = "http://example.com/";

    /// <inheritdoc/>
    public override string Name => "draft";

    /// <inheritdoc/>
    public override string Summary => "Write a first ontology for a database: draft --database <kind> --connection <information> [--base <IRI>]";

    /// <inheritdoc/>
    protected override int RunAndThrow(ScOWLInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        CommandOptions options = CommandOptions.Parse(invocation.Arguments, DatabaseOptions.DatabaseOption, DatabaseOptions.ConnectionOption, BaseOption);
        if (options.Others.Count > 0)
        {
            throw new UsageException($"unexpected argument '{options.Others[0]}'.");
        }

        string start = options.Optional(BaseOption) ?? UsualBase;
        if (!OntologyDraft.CanStartWith(start))
        {
            throw new UsageException($"{BaseOption} needs an IRI that ends in / or #, such as {UsualBase}, not '{start}'.");
        }

        using IDatabaseSession session = DatabaseOptions.Open(options, providers, readVariable, invocation.Cancellation);
        OntologyDraft draft = OntologyDraft.Create(session.ReadColumns(), session.ReadKeys(), start);
        foreach (string omission in draft.Omissions)
        {
            Warn(invocation, omission);
        }

        if (draft.IsEmpty)
        {
            invocation.Error.WriteLine("scowl draft: there is no table to describe.");
            return ScOWLExitCodes.Failure;
        }

        draft.Write(invocation.Output);
        return ScOWLExitCodes.Success;
    }
}
