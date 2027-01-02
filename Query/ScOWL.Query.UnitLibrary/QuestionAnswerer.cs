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
        ThrowIfATextIsUsedAsANumber(plan, session);
        if (plan.Query is null)
        {
            return plan.AlwaysHasAnAnswer ? [[.. plan.Variables.Select(variable => variable.WhenEmpty)]] : [];
        }

        return session.Run(plan.Query, cancellationToken)
            .Select(row => (IReadOnlyList<RdfTerm?>)[.. plan.Variables.Select(variable => ReadTerm(variable, row))]);
    }

    /// <summary>
    /// Refuses a question that a database would answer wrongly: one that compares, sorts or calculates with a column of texts
    /// that the ontology files call numbers. As texts, 100 comes before 60, and as a number, a text can become 0. It also
    /// refuses one that converts a column which holds no texts, because each database writes such a value in its own way.
    /// </summary>
    /// <param name="plan">The plan.</param>
    /// <param name="session">The database.</param>
    /// <exception cref="QuestionException">The question uses such a column. The message names it.</exception>
    public static void ThrowIfATextIsUsedAsANumber(QuestionPlan plan, IDatabaseSession session)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(session);
        foreach ((TableName table, string column) in plan.TextColumns)
        {
            if (!session.HoldsTexts(table, column))
            {
                throw new QuestionException($"The column {column} of the table {table} does not hold texts, and each database writes its values in its own way. ScOWL uses xsd:string, and reads a number from a text, only with a column of texts.");
            }
        }

        foreach ((TableName table, string column) in plan.NumberColumns)
        {
            if (session.HoldsTexts(table, column))
            {
                throw new QuestionException($"The column {column} of the table {table} holds texts, but the question or the ontology files use it as numbers. ScOWL does not compare, sort or calculate with it, because '100' would come before '60', and a text could count as 0. Give the column a number type, or link a view that turns its texts into numbers.");
            }
        }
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
        try
        {
            return source.Shape.CreateTerm(values);
        }
        catch (QuestionException exception)
        {
            string place = source.Columns.Count == 0
                ? $"The value of ?{variable.Name}"
                : string.Join(" or ", source.Columns.Select(column => $"The column {column.Column} of the table {column.Table}"));
            throw new QuestionException($"{place} {exception.Message} Correct the rr:datatype in the mapping, or the data.");
        }
    }
}
