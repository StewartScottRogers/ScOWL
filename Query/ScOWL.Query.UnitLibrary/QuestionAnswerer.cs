using ScOWL.Databases.Abstractions;
using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>Runs a plan and turns rows into answers in the ontology's terms.</summary>
public static class QuestionAnswerer
{
    /// <summary>Hands over the answers one at a time, without holding them all in memory.</summary>
    /// <param name="plan">The plan.</param>
    /// <param name="session">The database.</param>
    /// <param name="cancellationToken">Stops between answers.</param>
    /// <returns>The answers. Each has a term for each of the plan's variables, in order, or null where there is no value.</returns>
    public static IEnumerable<IReadOnlyList<RdfTerm?>> Answer(QuestionPlan plan, IDatabaseSession session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(session);
        if (plan.Query is null)
        {
            return plan.AlwaysHasAnAnswer ? [[.. plan.Variables.Select(variable => variable.WhenEmpty)]] : [];
        }

        return session.Run(plan.Query, cancellationToken)
            .Select(row => (IReadOnlyList<RdfTerm?>)[.. plan.Variables.Select(variable => ReadTerm(variable, row))]);
    }

    private static RdfTerm? ReadTerm(AnswerVariable variable, IReadOnlyList<object?> row)
    {
        AnswerSource? source = variable.Sources.FirstOrDefault(candidate => row[candidate.FirstPosition] is not null);
        if (source is null)
        {
            return variable.WhenEmpty;
        }

        object[] values = Enumerable.Range(source.FirstPosition, source.Count)
            .Select(position => row[position]!)
            .ToArray();
        return source.Shape.CreateTerm(values);
    }
}
