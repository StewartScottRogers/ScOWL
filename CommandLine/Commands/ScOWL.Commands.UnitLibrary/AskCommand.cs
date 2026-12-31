using System.Globalization;
using ScOWL.Command.Abstractions;
using ScOWL.Databases.Abstractions;
using ScOWL.Mapping;
using ScOWL.Ontology;
using ScOWL.Query;
using ScOWL.Rdf;

namespace ScOWL.Commands;

/// <summary><c>scowl ask</c>: answers a SPARQL question from a database.</summary>
/// <param name="readers">The formats it can read.</param>
/// <param name="files">Where it reads files from.</param>
/// <param name="providers">The databases it can connect to.</param>
/// <param name="readVariable">Reads an environment variable.</param>
public sealed class AskCommand(
    IReadOnlyList<IRdfReader> readers,
    IFileSource files,
    IReadOnlyList<IDatabaseProvider> providers,
    Func<string, string?> readVariable) : OntologyCommand(readers, files)
{
    private const string QueryOption = "--query";
    private const string QueryFileOption = "--query-file";
    private const string FormatOption = "--format";
    private const string MostAnswersOption = "--most-answers";

    /// <inheritdoc/>
    public override string Name => "ask";

    /// <inheritdoc/>
    public override string Summary => "Answer a SPARQL question: ask --ontology <file or folder>... --database <kind> --connection <information> --query <SPARQL> [--format csv|json] [--most-answers <number>]";

    /// <inheritdoc/>
    protected override int RunOnOntology(ScOWLInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        CommandOptions options = CommandOptions.Parse(
            invocation.Arguments, OntologyOption, DatabaseOptions.DatabaseOption, DatabaseOptions.ConnectionOption, QueryOption, QueryFileOption, FormatOption, MostAnswersOption);
        if (options.Others.Count > 0)
        {
            throw new UsageException($"unexpected argument '{options.Others[0]}'.");
        }

        IAnswerWriter writer = options.Optional(FormatOption) switch
        {
            null or "csv" => new CsvAnswerWriter(invocation.Output),
            "json" => new JsonAnswerWriter(invocation.Output),
            string other => throw new UsageException($"unknown format '{other}'. Supported: csv, json."),
        };
        int? mostAnswers = ReadMostAnswers(options);
        Question question = SparqlParser.Parse(ReadQuery(options));
        (OntologyModel ontology, DatabaseMapping mapping) = Load(options.All(OntologyOption), invocation.Error);
        QuestionPlan plan = new QuestionPlanner(ontology, mapping).Plan(question);
        using IDatabaseSession session = DatabaseOptions.Open(options, providers, readVariable);
        IEnumerable<IReadOnlyList<RdfTerm?>> answers = QuestionAnswerer.Answer(plan, session, invocation.Cancellation);
        writer.Write(question.Variables, mostAnswers is int most ? Shorten(answers, most, invocation.Error) : answers);
        return ScOWLExitCodes.Success;
    }

    private static int? ReadMostAnswers(CommandOptions options)
    {
        string? text = options.Optional(MostAnswersOption);
        if (text is null)
        {
            return null;
        }

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int most)
            ? most
            : throw new UsageException($"{MostAnswersOption} needs a whole number, not '{text}'.");
    }

    // Says so when it leaves answers out, so that nobody takes a part for the whole.
    private static IEnumerable<IReadOnlyList<RdfTerm?>> Shorten(IEnumerable<IReadOnlyList<RdfTerm?>> answers, int most, TextWriter error)
    {
        int count = 0;
        foreach (IReadOnlyList<RdfTerm?> answer in answers)
        {
            if (count++ == most)
            {
                error.WriteLine($"scowl ask: there are more answers. These are the first {most}. Narrow the question, or use LIMIT and OFFSET.");
                yield break;
            }

            yield return answer;
        }
    }

    private string ReadQuery(CommandOptions options)
    {
        string? query = options.Optional(QueryOption);
        string? path = options.Optional(QueryFileOption);
        switch (query, path)
        {
            case (string text, null):
                return text;
            case (null, string file):
                using (TextReader reader = Files.Open(file))
                {
                    return reader.ReadToEnd();
                }

            default:
                throw new UsageException($"give either {QueryOption} or {QueryFileOption}.");
        }
    }
}
