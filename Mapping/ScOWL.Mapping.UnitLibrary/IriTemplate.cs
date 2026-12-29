using System.Text;
using System.Text.RegularExpressions;

namespace ScOWL.Mapping;

/// <summary>Makes the IRI of a thing from columns of its row, as in <c>http://example.com/customer/{CustomerID}</c>.</summary>
public sealed class IriTemplate : IEquatable<IriTemplate>
{
    private readonly string[] _literals;
    private readonly Regex _pattern;

    private IriTemplate(string text, string[] literals, string[] columns)
    {
        Text = text;
        Columns = columns;
        _literals = literals;
        string pattern = Regex.Escape(literals[0]) + string.Concat(literals.Skip(1).Select(literal => @"([A-Za-z0-9\-._~%\u0080-\uFFFF]+)" + Regex.Escape(literal)));
        _pattern = new Regex($@"\A{pattern}\z", RegexOptions.CultureInvariant);
    }

    /// <summary>Gets the template as written.</summary>
    public string Text { get; }

    /// <summary>Gets the columns, in order. There are none when every row has the same IRI.</summary>
    public IReadOnlyList<string> Columns { get; }

    /// <summary>Reads a template.</summary>
    /// <param name="text">The template. A backslash before a brace makes it an ordinary character.</param>
    /// <returns>The template.</returns>
    /// <exception cref="FormatException">The template is not one ScOWL can use.</exception>
    public static IriTemplate Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        List<string> literals = [];
        List<string> columns = [];
        StringBuilder part = new();
        bool isInColumn = false;
        for (int index = 0; index < text.Length; index++)
        {
            char character = text[index];
            if (character == '\\' && index + 1 < text.Length)
            {
                part.Append(text[++index]);
            }
            else if (character == (isInColumn ? '}' : '{'))
            {
                (isInColumn ? columns : literals).Add(part.ToString());
                part.Clear();
                isInColumn = !isInColumn;
            }
            else
            {
                part.Append(character);
            }
        }

        literals.Add(part.ToString());
        if (isInColumn || columns.Count == 0 || columns.Contains(string.Empty))
        {
            throw new FormatException($"the template '{text}' needs a column in braces, such as {{CustomerID}}");
        }

        // With {A}-{B}, the values 1-2 and 3 would make the same IRI as 1 and 2-3.
        bool isAmbiguous = literals.Skip(1).SkipLast(1).Any(literal => literal.All(IsPlain));
        if (isAmbiguous)
        {
            throw new FormatException($"the template '{text}' needs a character such as '/' or ';' between its columns");
        }

        return new IriTemplate(text, [.. literals], [.. columns.Select(SqlIdentifier.Unquote)]);
    }

    /// <summary>Makes a template without columns, which gives every row the same IRI.</summary>
    /// <param name="iri">The IRI. A brace in it is an ordinary character.</param>
    /// <returns>The template.</returns>
    public static IriTemplate Always(string iri)
    {
        ArgumentNullException.ThrowIfNull(iri);
        return new IriTemplate(iri, [iri], []);
    }

    /// <summary>Makes an IRI.</summary>
    /// <param name="values">A value for each column.</param>
    /// <returns>The IRI.</returns>
    public string Format(IReadOnlyList<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        StringBuilder iri = new(_literals[0]);
        for (int index = 0; index < Columns.Count; index++)
        {
            iri.Append(Encode(values[index])).Append(_literals[index + 1]);
        }

        return iri.ToString();
    }

    /// <summary>Finds the column values that make an IRI.</summary>
    /// <param name="iri">The IRI.</param>
    /// <returns>A value for each column, or null when no row can have this IRI.</returns>
    public IReadOnlyList<string>? Match(string iri)
    {
        ArgumentNullException.ThrowIfNull(iri);
        Match match = _pattern.Match(iri);
        return match.Success
            ? match.Groups.Values.Skip(1).Select(group => Uri.UnescapeDataString(group.Value)).ToArray()
            : null;
    }

    /// <summary>Tells whether two templates make the same IRI from the same values.</summary>
    /// <param name="other">The other template.</param>
    /// <returns>Whether they do. The names of their columns may differ.</returns>
    public bool HasSameShapeAs(IriTemplate other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return _literals.SequenceEqual(other._literals, StringComparer.Ordinal);
    }

    /// <summary>Tells whether no IRI can ever come from both templates.</summary>
    /// <param name="other">The other template.</param>
    /// <returns>Whether that is certain.</returns>
    public bool NeverMeets(IriTemplate other)
    {
        ArgumentNullException.ThrowIfNull(other);
        (string first, string second) = (_literals[0], other._literals[0]);
        return !first.StartsWith(second, StringComparison.Ordinal) && !second.StartsWith(first, StringComparison.Ordinal);
    }

    /// <inheritdoc/>
    public bool Equals(IriTemplate? other) => other is not null && Text == other.Text;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as IriTemplate);

    /// <inheritdoc/>
    public override int GetHashCode() => Text.GetHashCode(StringComparison.Ordinal);

    /// <inheritdoc/>
    public override string ToString() => Text;

    // R2RML keeps letters of every language as they are, and encodes the rest.
    private static string Encode(string value) =>
        string.Concat(value.Select(character => IsPlain(character) ? character.ToString() : Uri.HexEscape(character)));

    private static bool IsPlain(char character) =>
        char.IsAsciiLetterOrDigit(character) || character is '-' or '.' or '_' or '~' || character >= '\u0080';
}
