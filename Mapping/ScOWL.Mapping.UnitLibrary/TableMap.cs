using ScOWL.Databases.Abstractions;
using ScOWL.Rdf;

namespace ScOWL.Mapping;

/// <summary>Says what the rows of one table mean. R2RML calls it a triples map.</summary>
/// <param name="Id">Its name in the ontology files.</param>
/// <param name="Table">The table or view.</param>
/// <param name="Subject">Makes the IRI of the thing that a row describes.</param>
/// <param name="Classes">The IRIs of the classes of that thing.</param>
/// <param name="Properties">What the row says about the thing.</param>
public sealed record TableMap(
    string Id,
    TableName Table,
    IriTemplate Subject,
    IReadOnlyList<string> Classes,
    IReadOnlyList<PropertyMap> Properties);

/// <summary>Links a property to where its value is.</summary>
/// <param name="Property">The property's IRI.</param>
/// <param name="Value">Where the value is.</param>
public sealed record PropertyMap(string Property, ValueMap Value);

/// <summary>Where the value of a property is.</summary>
public abstract record ValueMap;

/// <summary>The value is in a column.</summary>
/// <param name="Column">The column.</param>
/// <param name="Datatype">The IRI of the datatype, or null to follow the column's own type.</param>
/// <param name="Language">The language of the text, or null.</param>
public sealed record ColumnValue(string Column, string? Datatype, string? Language) : ValueMap;

/// <summary>The value is another thing, whose IRI comes from columns of the same row.</summary>
/// <param name="Template">Makes the IRI.</param>
public sealed record TemplateValue(IriTemplate Template) : ValueMap;

/// <summary>The value is the same for every row. R2RML calls it a constant.</summary>
/// <param name="Term">The value: a thing, a text, a number or another literal.</param>
public sealed record ConstantValue(RdfTerm Term) : ValueMap;

/// <summary>The value is the thing that a row of another map describes.</summary>
/// <param name="ParentId">The other map's name.</param>
/// <param name="Joins">The pairs of columns that must be equal. Without any, both maps read the same row.</param>
public sealed record LinkValue(string ParentId, IReadOnlyList<ColumnPair> Joins) : ValueMap;

/// <summary>Two columns that must be equal for two rows to belong together.</summary>
/// <param name="Child">The column of the row that has the property.</param>
/// <param name="Parent">The column of the row that is the value.</param>
public sealed record ColumnPair(string Child, string Parent);
