using ScOWL.Foundation;

namespace ScOWL.Rdf;

/// <summary>A file breaks the rules of its format.</summary>
/// <param name="sourceName">The file.</param>
/// <param name="line">The line, counted from 1.</param>
/// <param name="column">The column, counted from 1.</param>
/// <param name="problem">What is wrong.</param>
public sealed class RdfFormatException(string sourceName, int line, int column, string problem)
    : ScOWLException($"{sourceName}({line},{column}): {problem}")
{
    /// <summary>Gets the line of the problem, counted from 1.</summary>
    public int Line { get; } = line;
}
