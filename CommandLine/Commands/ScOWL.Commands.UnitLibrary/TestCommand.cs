using ScOWL.Command.Abstractions;
using ScOWL.Databases.Abstractions;
using ScOWL.Foundation;
using ScOWL.Mapping;
using ScOWL.Ontology;
using ScOWL.Query;
using ScOWL.Rdf;

namespace ScOWL.Commands;

/// <summary><c>scowl test</c>: asks saved questions, and compares each answer with the one saved beside it.</summary>
/// <param name="readers">The formats it can read.</param>
/// <param name="files">Where it reads files from.</param>
/// <param name="providers">The databases it can connect to.</param>
/// <param name="readVariable">Reads an environment variable.</param>
public sealed class TestCommand(
    IReadOnlyList<IRdfReader> readers,
    IFileSource files,
    IReadOnlyList<IDatabaseProvider> providers,
    Func<string, string?> readVariable) : OntologyCommand(readers, files)
{
    private const string QuestionsOption = "--questions";
    private const string QuestionExtension = ".rq";

    /// <inheritdoc/>
    public override string Name => "test";

    /// <inheritdoc/>
    public override string Summary => "Compare the answers to saved questions (.rq) with the expected ones (.csv): test --ontology <file or folder>... --database <kind> --connection <information> --questions <folder> [--timeout <seconds>]";

    /// <inheritdoc/>
    protected override int RunOnOntology(ScOWLInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        CommandOptions options = CommandOptions.Parse(invocation.Arguments, OntologyOption, DatabaseOptions.DatabaseOption, DatabaseOptions.ConnectionOption, QuestionsOption, TimeLimit.Option);
        if (options.Others.Count > 0)
        {
            throw new UsageException($"unexpected argument '{options.Others[0]}'.");
        }

        string folder = options.Required(QuestionsOption);
        int? seconds = TimeLimit.Read(options);
        IReadOnlyList<string> questions = Files.List(folder, [QuestionExtension]);
        if (questions.Count == 0)
        {
            throw new ScOWLException($"There are no questions ({QuestionExtension}) in {folder}.");
        }

        (OntologyModel ontology, DatabaseMapping mapping) = Load(options.All(OntologyOption), invocation.Error);
        QuestionPlanner planner = new(ontology, mapping);
        IDatabaseSession? session = null;
        int right = 0;
        foreach (string path in questions)
        {
            // Each question has the whole time. A database that was stopped can have lost its session, so the next gets a new one.
            session ??= DatabaseOptions.Open(options, providers, readVariable, invocation.Cancellation);
            IReadOnlyList<string> problems;
            using (TimeLimit limit = new(seconds, invocation.Cancellation))
            {
                try
                {
                    problems = FindProblems(path, planner, session, limit.Token);
                }
                catch (OperationCanceledException) when (limit.HasPassed)
                {
                    problems = [limit.Message];
                }

                if (limit.HasPassed)
                {
                    session.Dispose();
                    session = null;
                }
            }

            right += problems.Count == 0 ? 1 : 0;
            invocation.Output.WriteLine($"{(problems.Count == 0 ? "right" : "WRONG")}  {path}");
            foreach (string problem in problems)
            {
                invocation.Output.WriteLine($"       {problem}");
            }
        }

        session?.Dispose();
        invocation.Output.WriteLine($"{right} of {questions.Count} questions have the expected answer.");
        return right == questions.Count ? ScOWLExitCodes.Success : ScOWLExitCodes.Failure;
    }

    // One question that cannot be answered says nothing about the others, so they are still asked.
    private IReadOnlyList<string> FindProblems(string path, QuestionPlanner planner, IDatabaseSession session, CancellationToken cancellation)
    {
        try
        {
            Question question = SparqlParser.Parse(Read(path));
            using StringWriter answer = new();
            new CsvAnswerWriter(answer).Write(question.Variables, QuestionAnswerer.Answer(planner.Plan(question), session, cancellation));
            return Compare(Path.ChangeExtension(path, ".csv"), CsvTable.Read(answer.ToString()), question.Order.Count > 0);
        }
        catch (ScOWLException exception)
        {
            return [exception.Message];
        }
    }

    private IReadOnlyList<string> Compare(string expectedPath, IReadOnlyList<IReadOnlyList<string>> answer, bool hasOrder)
    {
        IReadOnlyList<IReadOnlyList<string>> expected;
        try
        {
            expected = CsvTable.Read(Read(expectedPath));
        }
        catch (ScOWLException exception)
        {
            return [$"There is no expected answer in {expectedPath}: {exception.Message}"];
        }

        return AnswerComparison.FindDifferences(expected, answer, hasOrder);
    }

    private string Read(string path)
    {
        using TextReader reader = Files.Open(path);
        return reader.ReadToEnd();
    }
}
