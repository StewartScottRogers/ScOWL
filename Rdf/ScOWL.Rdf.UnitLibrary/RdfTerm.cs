namespace ScOWL.Rdf;

/// <summary>One part of an RDF statement: an <see cref="Iri"/>, a <see cref="BlankNode"/> or a <see cref="Literal"/>.</summary>
public abstract record RdfTerm;

/// <summary>A name that is the same everywhere, such as <c>http://example.com/Customer</c>.</summary>
/// <param name="Value">The absolute IRI.</param>
public sealed record Iri(string Value) : RdfTerm
{
    /// <inheritdoc/>
    public override string ToString() => $"<{Value}>";
}

/// <summary>A thing without a name of its own. Its label means something only inside one file.</summary>
/// <param name="Label">The label.</param>
public sealed record BlankNode(string Label) : RdfTerm
{
    /// <inheritdoc/>
    public override string ToString() => $"_:{Label}";
}

/// <summary>A value, such as a text or a number.</summary>
/// <param name="Text">The value as written.</param>
/// <param name="Datatype">The IRI of its datatype.</param>
/// <param name="Language">Its language tag, in lower case, or null.</param>
public sealed record Literal(string Text, string Datatype = Vocabulary.XsdString, string? Language = null) : RdfTerm
{
    /// <inheritdoc/>
    public override string ToString() => $"\"{Text}\"";
}
