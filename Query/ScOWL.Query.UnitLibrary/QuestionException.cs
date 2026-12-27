using ScOWL.Foundation;

namespace ScOWL.Query;

/// <summary>A question cannot be read, or asks for something ScOWL does not support or the ontology does not cover.</summary>
/// <param name="message">What is wrong.</param>
public sealed class QuestionException(string message) : ScOWLException(message);
