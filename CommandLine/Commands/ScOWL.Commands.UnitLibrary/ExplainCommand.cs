using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using ScOWL.Command.Abstractions;
using ScOWL.Databases.Abstractions;
using ScOWL.Mapping;
using ScOWL.Ontology;
using ScOWL.Query;
using ScOWL.Rdf;

namespace ScOWL.Commands;

/// <summary><c>scowl explain</c>: shows the SQL that a question becomes, without running it.</summary>
/// <param name="readers">The formats it can read.</param>
/// <param name="files">Where it reads files from.</param>
/// <param name="providers">The databases it can connect to.</param>
/// <param name="readVariable">Reads an environment variable.</param>
public sealed class ExplainCommand(
    IReadOnlyList<IRdfReader> readers,
    IFileSource files,
    IReadOnlyList<IDatabaseProvider> providers,
    Func<string, string?> readVariable) : OntologyCommand(readers, files)
{
    /// <inheritdoc/>
    public override string Name => "explain";

    /// <inheritdoc/>
    public override string Summary => "Show the SQL of a question without running it: explain --ontology <file or folder>... --database <kind> --connection <information> --query <SPARQL>";

    /// <inheritdoc/>
    protected override int RunOnOntology(ScOWLInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        CommandOptions options = CommandOptions.Parse(
            invocation.Arguments, OntologyOption, DatabaseOptions.DatabaseOption, DatabaseOptions.ConnectionOption, QuestionOptions.QueryOption, QuestionOptions.QueryFileOption);
        if (options.Others.Count > 0)
        {
            throw new UsageException($"unexpected argument '{options.Others[0]}'.");
        }

        Question question = SparqlParser.Parse(QuestionOptions.Read(options, Files));
        (OntologyModel ontology, DatabaseMapping mapping) = Load(options.All(OntologyOption), invocation.Error);
        foreach (string doubt in QuestionReview.FindDoubts(question))
        {
            Warn(invocation, doubt);
        }

        QuestionPlan plan = new QuestionPlanner(ontology, mapping).Plan(question);
        using IDatabaseSession session = DatabaseOptions.Open(options, providers, readVariable, invocation.Cancellation);
        if (plan.Query is null)
        {
            invocation.Output.WriteLine("-- ScOWL sends no SQL. The ontology and the question already show that nothing can match.");
            return ScOWLExitCodes.Success;
        }

        QuestionAnswerer.ThrowIfATextIsUsedAsANumber(plan, session);
        Write(session.Explain(plan.Query), invocation.Output);
        return ScOWLExitCodes.Success;
    }

    private static void Write(DatabaseStatement statement, TextWriter output)
    {
        output.WriteLine(statement.Text);
        if (statement.Values.Count == 0)
        {
            return;
        }

        output.WriteLine();
        output.WriteLine("-- The values for the places in it, in order:");
        foreach ((int index, object value) in statement.Values.Index())
        {
            output.WriteLine($"-- {index + 1}: {WriteValue(value)}");
        }
    }

    private static string WriteValue(object value) => value switch
    {
        // Writes a line break as \n, so that a value cannot end the comment it stands in and look like SQL.
        // JsonSerializer would need reflection, which file-based apps and programs published ahead of time turn off.
        string text => $"\"{JsonEncodedText.Encode(text, JavaScriptEncoder.UnsafeRelaxedJsonEscaping)}\"",
        bool truth => truth ? "true" : "false",
        IFormattable other => other.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()!,
    };
}
