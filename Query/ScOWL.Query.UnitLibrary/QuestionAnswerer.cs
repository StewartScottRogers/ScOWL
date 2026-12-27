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
    /// <returns>The answers. Each has a term for each of the plan's variables, in order.</returns>
    public static IEnumerable<IReadOnlyList<RdfTerm>> Answer(QuestionPlan plan, IDatabaseSession session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(session);
        return plan.Query is null
            ? []
            : session.Run(plan.Query, cancellationToken).Select(row => (IReadOnlyList<RdfTerm>)[.. plan.Variables.Select(variable => ReadTerm(variable, row))]);
    }

    private static RdfTerm ReadTerm(AnswerVariable variable, IReadOnlyList<object?> row)
    {
        AnswerSource source = variable.Sources.First(candidate => row[candidate.FirstPosition] is not null);
        object[] values = Enumerable.Range(source.FirstPosition, source.Count)
            .Select(position => row[position]!)
            .ToArray();
        return source.Shape.CreateTerm(values);
    }
}
