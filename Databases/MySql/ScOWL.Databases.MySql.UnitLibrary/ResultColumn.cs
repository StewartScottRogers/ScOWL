namespace ScOWL.Databases.MySql;

/// <summary>What the server says about one column of an answer.</summary>
/// <param name="Type">The number of its type.</param>
/// <param name="Length">The most characters that it takes to show a value.</param>
/// <param name="IsUnsigned">Whether its numbers are never below zero.</param>
/// <param name="IsBinary">Whether it holds bytes, and not letters.</param>
internal sealed record ResultColumn(byte Type, uint Length, bool IsUnsigned, bool IsBinary);
