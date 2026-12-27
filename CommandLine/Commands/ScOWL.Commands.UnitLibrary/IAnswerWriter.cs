using ScOWL.Rdf;

namespace ScOWL.Commands;

/// <summary>Writes answers in one of the W3C's formats for them, one at a time as they arrive.</summary>
internal interface IAnswerWriter
{
    /// <summary>Writes every answer.</summary>
    void Write(IReadOnlyList<string> variables, IEnumerable<IReadOnlyList<RdfTerm?>> answers);
}
