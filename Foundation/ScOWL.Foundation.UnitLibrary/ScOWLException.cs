namespace ScOWL.Foundation;

/// <summary>A problem to tell the user about: a bad file, a bad question, or a database that refused.</summary>
/// <param name="message">What is wrong, in words the user can act on.</param>
/// <param name="innerException">The cause, if there is one.</param>
public class ScOWLException(string message, Exception? innerException = null) : Exception(message, innerException);
