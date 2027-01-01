using ScOWL.Mapping;

namespace ScOWL.Query;

/// <summary>A table that can answer a pattern, and how one of its rows says what the pattern asks.</summary>
/// <param name="Map">What the table's rows mean.</param>
/// <param name="Value">
/// Where the value of a property is, or null when the table's own class answers. A row without the value says nothing.
/// </param>
/// <param name="Role">Which parts of the row the pattern's subject and object are.</param>
/// <param name="KnownDatatype">The datatype that the ontology names for the property, or null.</param>
internal sealed record Candidate(TableMap Map, ValueMap? Value, CandidateRole Role, string? KnownDatatype = null);

/// <summary>Which parts of a row a pattern asks about.</summary>
internal enum CandidateRole
{
    /// <summary>The row's thing has the property, and the value is its object.</summary>
    Property,

    /// <summary>The value has an inverse property, and the row's thing is its object.</summary>
    Inverse,

    /// <summary>The row's thing is in the class.</summary>
    ClassOfThing,

    /// <summary>The value is in the class.</summary>
    ClassOfValue,
}
