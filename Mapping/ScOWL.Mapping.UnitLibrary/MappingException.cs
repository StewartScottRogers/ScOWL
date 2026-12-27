using ScOWL.Foundation;

namespace ScOWL.Mapping;

/// <summary>The links between the ontology and the tables are incomplete, or use something ScOWL does not support.</summary>
/// <param name="message">What is wrong, and where.</param>
public sealed class MappingException(string message) : ScOWLException(message);
