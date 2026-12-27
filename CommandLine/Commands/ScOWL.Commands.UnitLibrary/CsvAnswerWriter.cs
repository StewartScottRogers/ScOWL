using ScOWL.Rdf;

namespace ScOWL.Commands;

/// <summary>Writes SPARQL 1.1 Query Results CSV: the plain values, without their datatypes.</summary>
internal sealed class CsvAnswerWriter(TextWriter output) : IAnswerWriter
{
    // The format ends every line in the same way on every computer.
    private const string LineEnd = "\r\n";

    public void Write(IReadOnlyList<string> variables, IEnumerable<IReadOnlyList<RdfTerm?>> answers)
    {
        output.Write(string.Join(',', variables) + LineEnd);
        foreach (IReadOnlyList<RdfTerm?> answer in answers)
        {
            output.Write(string.Join(',', answer.Select(TextOf)) + LineEnd);
        }
    }

    private static string TextOf(RdfTerm? term)
    {
        string text = term switch
        {
            null => string.Empty,
            Iri iri => iri.Value,
            _ => ((Literal)term).Text,
        };
        return text.AsSpan().IndexOfAny("\",\r\n") < 0 ? text : $"\"{text.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
