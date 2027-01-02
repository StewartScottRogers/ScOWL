using System.Globalization;
using ScOWL.Mapping;
using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>How the values of a row's slots become one term of an answer.</summary>
public abstract record TermShape
{
    /// <summary>Makes the term.</summary>
    /// <param name="values">The values of its slots, none of them null.</param>
    /// <returns>The term.</returns>
    public abstract RdfTerm CreateTerm(IReadOnlyList<object> values);

    /// <summary>Writes a database value as RDF writes it, and names its datatype.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text and the datatype's IRI.</returns>
    internal static (string Text, string Datatype) Write(object value) => value switch
    {
        string text => (text, Vocabulary.XsdString),
        bool truth => (truth ? "true" : "false", Vocabulary.XsdBoolean),
        long whole => (whole.ToString(CultureInfo.InvariantCulture), Vocabulary.XsdInteger),
        decimal exact => (exact.ToString("0.############################", CultureInfo.InvariantCulture), Vocabulary.XsdDecimal),
        double real => (WriteReal(real), Vocabulary.XsdDouble),
        DateOnly date => (date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Vocabulary.XsdDate),
        DateTime moment => (moment.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFFK", CultureInfo.InvariantCulture), Vocabulary.XsdDateTime),
        DateTimeOffset { Offset.Ticks: 0 } moment => Write(moment.UtcDateTime),
        DateTimeOffset moment => (moment.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFFzzz", CultureInfo.InvariantCulture), Vocabulary.XsdDateTime),
        byte[] bytes => (Convert.ToHexString(bytes), Vocabulary.XsdHexBinary),
        _ => throw new NotSupportedException($"A database value of type {value.GetType().Name} is not expected."),
    };

    private static string WriteReal(double real) => real switch
    {
        double.PositiveInfinity => "INF",
        double.NegativeInfinity => "-INF",
        _ => real.ToString("R", CultureInfo.InvariantCulture),
    };
}

/// <summary>An IRI, made from one slot for each column of a template.</summary>
/// <param name="Template">The template.</param>
public sealed record IriShape(IriTemplate Template) : TermShape
{
    /// <inheritdoc/>
    public override RdfTerm CreateTerm(IReadOnlyList<object> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return new Iri(Template.Format([.. values.Select(value => Write(value).Text)]));
    }
}

/// <summary>The same term in every row of a block, which needs no slot by itself.</summary>
/// <param name="Term">The term.</param>
internal sealed record FixedShape(RdfTerm Term) : TermShape
{
    /// <inheritdoc/>
    public override RdfTerm CreateTerm(IReadOnlyList<object> values) => Term;
}

/// <summary>One of a few fixed terms, from one slot that holds its number.</summary>
/// <param name="Terms">The terms, from the smallest to the largest.</param>
internal sealed record ChoiceShape(IReadOnlyList<RdfTerm> Terms) : TermShape
{
    /// <inheritdoc/>
    public override RdfTerm CreateTerm(IReadOnlyList<object> values) => Terms[(int)(long)values[0]];
}

/// <summary>A literal, from one slot.</summary>
/// <param name="Datatype">The IRI of its datatype, or null to follow the column's own type.</param>
/// <param name="Language">Its language, or null.</param>
public sealed record LiteralShape(string? Datatype, string? Language) : TermShape
{
    /// <inheritdoc/>
    public override RdfTerm CreateTerm(IReadOnlyList<object> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        (string text, string ownDatatype) = Write(values[0]);
        if (Language is not null)
        {
            return new Literal(text, Vocabulary.RdfLangString, Language);
        }

        return Datatype is null
            ? new Literal(text, ownDatatype)
            : new Literal(DatatypeValues.Write(values[0], Datatype) ?? throw new QuestionException($"holds '{text}', which is no {Datatype}."), Datatype);
    }
}
