using ScOWL.Mapping;

namespace ScOWL.Query;

/// <summary>A table that can answer a pattern, and the value that it gives with its datatype, when the ontology names one.</summary>
/// <param name="Map">What the table's rows mean.</param>
/// <param name="Value">Where the value is, or null when the pattern asks only for a class.</param>
/// <param name="KnownDatatype">The datatype that the ontology names for the property, or null.</param>
internal sealed record Candidate(TableMap Map, ValueMap? Value, string? KnownDatatype);
