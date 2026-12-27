using ScOWL.Foundation;

namespace ScOWL.Ontology;

/// <summary>Two statements contradict each other. ScOWL never picks one.</summary>
/// <param name="problem">What they disagree about.</param>
/// <param name="first">The first statement.</param>
/// <param name="second">The second statement.</param>
public sealed class OntologyConflictException(string problem, SourcedTriple first, SourcedTriple second)
    : ScOWLException($"The ontology contradicts itself: {problem}. See {first.Origin} and {second.Origin}.");
