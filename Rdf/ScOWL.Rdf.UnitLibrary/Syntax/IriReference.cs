using System.Text.RegularExpressions;

namespace ScOWL.Rdf.Syntax;

/// <summary>Makes relative IRIs absolute, in the same way for every format.</summary>
public static partial class IriReference
{
    /// <summary>Makes an IRI absolute.</summary>
    /// <param name="iri">The IRI as written, such as <c>#Store</c>.</param>
    /// <param name="baseIri">The IRI that relative IRIs start from.</param>
    /// <returns>The absolute IRI, or null when the base does not allow one.</returns>
    public static string? Resolve(string iri, string baseIri)
    {
        ArgumentNullException.ThrowIfNull(iri);
        ArgumentNullException.ThrowIfNull(baseIri);
        if (SchemePattern().IsMatch(iri))
        {
            return iri;
        }

        // Joined by hand, because Uri would encode the letters of other languages.
        if (baseIri.Length > 0 && (iri.Length == 0 || iri[0] == '#'))
        {
            return baseIri.Split('#')[0] + iri;
        }

        return Uri.TryCreate(baseIri, UriKind.Absolute, out Uri? start) && Uri.TryCreate(start, iri, out Uri? whole)
            ? whole.AbsoluteUri
            : null;
    }

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9+.\-]*:")]
    private static partial Regex SchemePattern();
}
