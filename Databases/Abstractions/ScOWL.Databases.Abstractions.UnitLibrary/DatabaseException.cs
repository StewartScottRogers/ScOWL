using ScOWL.Foundation;

namespace ScOWL.Databases.Abstractions;

/// <summary>A database could not be reached, or refused. The message never holds the connection information.</summary>
/// <param name="message">What the database said.</param>
/// <param name="innerException">The cause, if there is one.</param>
public sealed class DatabaseException(string message, Exception? innerException = null) : ScOWLException(message, innerException);
