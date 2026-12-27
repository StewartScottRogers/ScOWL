using ScOWL.Foundation;

namespace ScOWL.Commands;

/// <summary>A command line that a command does not understand.</summary>
/// <param name="message">What is wrong.</param>
internal sealed class UsageException(string message) : ScOWLException(message);
