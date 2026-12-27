using System.Text.Encodings.Web;
using System.Text.Json;
using ScOWL.Rdf;

namespace ScOWL.Commands;

/// <summary>Writes SPARQL 1.1 Query Results JSON: every term with its kind and datatype.</summary>
internal sealed class JsonAnswerWriter(TextWriter output) : IAnswerWriter
{
    public void Write(IReadOnlyList<string> variables, IEnumerable<IReadOnlyList<RdfTerm?>> answers)
    {
        output.WriteLine($"{{\"head\":{{\"vars\":[{string.Join(',', variables.Select(Quote))}]}},\"results\":{{\"bindings\":[");
        string separator = string.Empty;
        foreach (IReadOnlyList<RdfTerm?> answer in answers)
        {
            output.WriteLine(separator + "{" + string.Join(',', variables.Zip(answer).Where(pair => pair.Second is not null).Select(pair => $"{Quote(pair.First)}:{WriteTerm(pair.Second!)}")) + "}");
            separator = ",";
        }

        output.WriteLine("]}}");
    }

    private static string WriteTerm(RdfTerm term) => term switch
    {
        Iri iri => $"{{\"type\":\"uri\",\"value\":{Quote(iri.Value)}}}",
        Literal { Language: string language } literal => $"{{\"type\":\"literal\",\"value\":{Quote(literal.Text)},\"xml:lang\":{Quote(language)}}}",
        Literal { Datatype: Vocabulary.XsdString } literal => $"{{\"type\":\"literal\",\"value\":{Quote(literal.Text)}}}",
        Literal literal => $"{{\"type\":\"literal\",\"value\":{Quote(literal.Text)},\"datatype\":{Quote(literal.Datatype)}}}",
        _ => throw new NotSupportedException($"An answer cannot be a {term.GetType().Name}."),
    };

    private static string Quote(string text) => $"\"{JsonEncodedText.Encode(text, JavaScriptEncoder.Default)}\"";
}
