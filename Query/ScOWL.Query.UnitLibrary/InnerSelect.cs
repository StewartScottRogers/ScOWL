using ScOWL.Databases.Abstractions;

namespace ScOWL.Query;

/// <summary>A planned inner question: its query, and what each of its results is.</summary>
internal sealed record InnerSelect(RelationalQuery Query, IReadOnlyList<InnerResult> Results);

/// <summary>One result of an inner question, and which of the things that its query returns make it up.</summary>
internal sealed record InnerResult(string Name, TermShape Shape, int FirstPosition, int Count);
