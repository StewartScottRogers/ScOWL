using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ScOWL.Rdf.Syntax;

/// <summary>
/// Reads the words that Turtle and SPARQL share: IRIs, prefixed names, literals, blank node labels and
/// variables. It skips white space and comments before each one. One scanner reads one text.
/// </summary>
/// <param name="text">The whole text.</param>
/// <param name="baseIri">The IRI that relative IRIs start from.</param>
/// <param name="createError">Makes the exception for a problem at a line and column.</param>
public sealed partial class TermScanner(string text, string baseIri, Func<int, int, string, Exception> createError)
{
    private readonly Dictionary<string, string> _namespaces = new(StringComparer.Ordinal);
    private string _baseIri = baseIri;
    private int _position;
    private int _countedPosition;
    private int _line = 1;
    private int _lineStart;

    /// <summary>Gets the line of the next word, counted from 1.</summary>
    public int Line
    {
        get
        {
            SkipSpace();
            CountLines();
            return _line;
        }
    }

    /// <summary>Gets the first character of the next word, or NUL at the end.</summary>
    public char Next
    {
        get
        {
            SkipSpace();
            return _position < text.Length ? text[_position] : '\0';
        }
    }

    /// <summary>Gets a value indicating whether nothing is left to read.</summary>
    public bool IsAtEnd
    {
        get
        {
            SkipSpace();
            return _position >= text.Length;
        }
    }

    /// <summary>Gets a value indicating whether the next word starts a literal.</summary>
    public bool IsAtLiteral =>
        Next is '"' or '\'' or '+' or '-' or (>= '0' and <= '9')
        || (Next == '.' && _position + 1 < text.Length && char.IsAsciiDigit(text[_position + 1]))
        || IsAtKeyword("true", StringComparison.Ordinal)
        || IsAtKeyword("false", StringComparison.Ordinal);

    /// <summary>Makes the exception for a problem at the next word.</summary>
    /// <param name="problem">What is wrong.</param>
    /// <returns>The exception to throw.</returns>
    public Exception Error(string problem)
    {
        SkipSpace();
        CountLines();
        return createError(_line, _position - _lineStart + 1, problem);
    }

    /// <summary>Takes a symbol if it is next.</summary>
    /// <param name="symbol">The symbol, such as <c>;</c>.</param>
    /// <returns>Whether it was there.</returns>
    public bool TryTake(string symbol)
    {
        SkipSpace();
        if (string.CompareOrdinal(text, _position, symbol, 0, symbol.Length) != 0)
        {
            return false;
        }

        _position += symbol.Length;
        return true;
    }

    /// <summary>Takes a symbol that must be next.</summary>
    /// <param name="symbol">The symbol.</param>
    public void Take(string symbol)
    {
        if (!TryTake(symbol))
        {
            throw Error($"expected '{symbol}'{FoundText()}.");
        }
    }

    /// <summary>Takes a keyword if it is next, in any mix of upper and lower case.</summary>
    /// <param name="keyword">The keyword, such as <c>SELECT</c>.</param>
    /// <returns>Whether it was there.</returns>
    public bool TryTakeKeyword(string keyword) => TryTakeKeyword(keyword, StringComparison.OrdinalIgnoreCase);

    /// <summary>Tells whether a keyword is next, in any mix of upper and lower case.</summary>
    /// <param name="keyword">The keyword.</param>
    /// <returns>Whether it is.</returns>
    public bool IsAtKeyword(string keyword) => IsAtKeyword(keyword, StringComparison.OrdinalIgnoreCase);

    /// <summary>Takes the keyword <c>a</c>, which stands for rdf:type, if it is next.</summary>
    /// <returns>Whether it was there.</returns>
    public bool TryTakeTypeKeyword() => TryTakeKeyword("a", StringComparison.Ordinal);

    /// <summary>Reads what follows PREFIX: a prefix and its IRI.</summary>
    public void ReadPrefixDeclaration()
    {
        Match name = Match(PrefixPattern(), "a prefix such as 'ex:'");
        _namespaces[name.Groups["prefix"].Value] = ReadIriReference();
    }

    /// <summary>Reads what follows BASE: the IRI that relative IRIs start from now on.</summary>
    public void ReadBaseDeclaration() => _baseIri = ReadIriReference();

    /// <summary>Reads an IRI, written in full or with a prefix.</summary>
    /// <returns>The absolute IRI.</returns>
    public Iri ReadIri()
    {
        if (Next == '<')
        {
            return new Iri(ReadIriReference());
        }

        int start = _position;
        Match name = Match(PrefixedNamePattern(), "an IRI or a prefixed name");
        if (!_namespaces.TryGetValue(name.Groups["prefix"].Value, out string? prefixIri))
        {
            _position = start;
            throw Error($"the prefix '{name.Groups["prefix"].Value}:' is not declared.");
        }

        return new Iri(prefixIri + LocalNameEscape().Replace(name.Groups["local"].Value, "$1"));
    }

    /// <summary>Reads a blank node label, such as <c>_:b1</c>.</summary>
    /// <returns>The blank node.</returns>
    public BlankNode ReadBlankNode() => new(Match(BlankNodePattern(), "a blank node label").Groups["label"].Value);

    /// <summary>Reads a variable, such as <c>?name</c>.</summary>
    /// <returns>Its name, without the question mark.</returns>
    public string ReadVariable() => Match(VariablePattern(), "a variable such as '?name'").Groups["name"].Value;

    /// <summary>Reads a whole number that is not negative.</summary>
    /// <returns>The number.</returns>
    public long ReadCount()
    {
        Match digits = Match(CountPattern(), "a whole number");
        return long.TryParse(digits.Value, NumberStyles.None, CultureInfo.InvariantCulture, out long count)
            ? count
            : throw Error($"{digits.Value} is too large.");
    }

    /// <summary>Reads a text, a number, or true or false.</summary>
    /// <returns>The literal.</returns>
    public Literal ReadLiteral()
    {
        if (Next is '"' or '\'')
        {
            return ReadTextLiteral();
        }

        if (TryTakeKeyword("true", StringComparison.Ordinal))
        {
            return new Literal("true", Vocabulary.XsdBoolean);
        }

        if (TryTakeKeyword("false", StringComparison.Ordinal))
        {
            return new Literal("false", Vocabulary.XsdBoolean);
        }

        Match number = Match(NumberPattern(), "a value");
        string datatype = number.Groups["double"].Success ? Vocabulary.XsdDouble
            : number.Groups["decimal"].Success ? Vocabulary.XsdDecimal
            : Vocabulary.XsdInteger;
        return new Literal(number.Value, datatype);
    }

    [GeneratedRegex(@"\G(?<prefix>\p{L}(?:[\p{L}\p{M}\p{N}_\-.\u00B7]*[\p{L}\p{M}\p{N}_\-\u00B7])?)?:")]
    private static partial Regex PrefixPattern();

    [GeneratedRegex(@"\G(?<prefix>\p{L}(?:[\p{L}\p{M}\p{N}_\-.\u00B7]*[\p{L}\p{M}\p{N}_\-\u00B7])?)?:(?<local>(?:(?:[\p{L}\p{N}_:]|%[0-9A-Fa-f]{2}|\\[_~.\-!$&'()*+,;=/?#@%])(?:(?:[\p{L}\p{M}\p{N}_\-.:\u00B7]|%[0-9A-Fa-f]{2}|\\[_~.\-!$&'()*+,;=/?#@%])*(?:[\p{L}\p{M}\p{N}_\-:\u00B7]|%[0-9A-Fa-f]{2}|\\[_~.\-!$&'()*+,;=/?#@%]))?)?)")]
    private static partial Regex PrefixedNamePattern();

    [GeneratedRegex(@"\\(.)")]
    private static partial Regex LocalNameEscape();

    [GeneratedRegex(@"\G<(?<iri>(?:[^\x00-\x20<>""{}|^`\\]|\\u[0-9A-Fa-f]{4}|\\U[0-9A-Fa-f]{8})*)>")]
    private static partial Regex IriPattern();

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9+.\-]*:")]
    private static partial Regex SchemePattern();

    [GeneratedRegex(@"\G_:(?<label>[\p{L}\p{N}_](?:[\p{L}\p{M}\p{N}_\-.\u00B7]*[\p{L}\p{M}\p{N}_\-\u00B7])?)")]
    private static partial Regex BlankNodePattern();

    [GeneratedRegex(@"\G[?$](?<name>[\p{L}\p{N}_][\p{L}\p{M}\p{N}_\u00B7]*)")]
    private static partial Regex VariablePattern();

    [GeneratedRegex(@"\G[0-9]+")]
    private static partial Regex CountPattern();

    [GeneratedRegex(@"\G[+-]?(?:(?<double>(?:[0-9]+\.[0-9]*|\.[0-9]+|[0-9]+)[eE][+-]?[0-9]+)|(?<decimal>[0-9]*\.[0-9]+)|[0-9]+)")]
    private static partial Regex NumberPattern();

    [GeneratedRegex(@"\G@(?<tag>[A-Za-z]+(?:-[A-Za-z0-9]+)*)")]
    private static partial Regex LanguagePattern();

    private static bool IsNameCharacter(char character) =>
        char.IsLetterOrDigit(character) || character is '_' or '-' or ':';

    private Literal ReadTextLiteral()
    {
        string value = ReadQuotedText();
        if (_position < text.Length && text[_position] == '@')
        {
            string tag = Match(LanguagePattern(), "a language tag").Groups["tag"].Value;
            return new Literal(value, Vocabulary.RdfLangString, tag.ToLowerInvariant());
        }

        bool hasDatatype = string.CompareOrdinal(text, _position, "^^", 0, 2) == 0;
        if (!hasDatatype)
        {
            return new Literal(value);
        }

        _position += 2;
        return new Literal(value, ReadIri().Value);
    }

    private string ReadQuotedText()
    {
        char quote = text[_position];
        string longQuote = new(quote, 3);
        bool isLong = string.CompareOrdinal(text, _position, longQuote, 0, 3) == 0;
        string end = isLong ? longQuote : quote.ToString();
        int start = _position;
        _position += end.Length;
        StringBuilder value = new();
        while (_position < text.Length)
        {
            if (string.CompareOrdinal(text, _position, end, 0, end.Length) == 0)
            {
                // A long text may end in quotes of its own: """She said "yes"""" ends at the last three.
                bool isQuoteInsideTheText = isLong && _position + 3 < text.Length && text[_position + 3] == quote;
                if (!isQuoteInsideTheText)
                {
                    _position += end.Length;
                    return value.ToString();
                }
            }

            char character = text[_position];
            if (!isLong && character is '\n' or '\r')
            {
                break;
            }

            if (character == '\\')
            {
                value.Append(ReadEscape());
                continue;
            }

            value.Append(character);
            _position++;
        }

        _position = start;
        throw Error($"the text has no closing {end}.");
    }

    private string ReadEscape()
    {
        char kind = _position + 1 < text.Length ? text[_position + 1] : '\0';
        if (kind is 'u' or 'U')
        {
            int length = kind == 'u' ? 4 : 8;
            string digits = text.Substring(_position + 2, Math.Min(length, text.Length - _position - 2));
            if (digits.Length != length || !TryDecode(digits, out string decoded))
            {
                throw Error($"\\{kind} needs {length} hexadecimal digits that name a character.");
            }

            _position += 2 + length;
            return decoded;
        }

        string? plain = kind switch
        {
            't' => "\t",
            'b' => "\b",
            'n' => "\n",
            'r' => "\r",
            'f' => "\f",
            '"' or '\'' or '\\' => kind.ToString(),
            _ => null,
        };
        if (plain is null)
        {
            throw Error("this backslash starts no known escape.");
        }

        _position += 2;
        return plain;
    }

    private static bool TryDecode(string digits, out string decoded)
    {
        bool isNumber = uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint code);
        bool isCharacter = isNumber && Rune.IsValid(code);
        decoded = isCharacter ? new Rune(code).ToString() : string.Empty;
        return isCharacter;
    }

    private string ReadIriReference()
    {
        string written = Match(IriPattern(), "an IRI in angle brackets").Groups["iri"].Value;
        string iri = Regex.Replace(written, @"\\u([0-9A-Fa-f]{4})|\\U([0-9A-Fa-f]{8})", escape =>
            TryDecode(escape.Groups[1].Value + escape.Groups[2].Value, out string decoded)
                ? decoded
                : throw Error($"{escape.Value} names no character."));
        if (SchemePattern().IsMatch(iri))
        {
            return iri;
        }

        // Joined by hand, because Uri would encode the letters of other languages.
        if (_baseIri.Length > 0 && (iri.Length == 0 || iri[0] == '#'))
        {
            return _baseIri.Split('#')[0] + iri;
        }

        return Uri.TryCreate(_baseIri, UriKind.Absolute, out Uri? start) && Uri.TryCreate(start, iri, out Uri? whole)
            ? whole.AbsoluteUri
            : throw Error($"<{iri}> cannot be made absolute from the base <{_baseIri}>.");
    }

    private bool TryTakeKeyword(string keyword, StringComparison comparison)
    {
        if (!IsAtKeyword(keyword, comparison))
        {
            return false;
        }

        _position += keyword.Length;
        return true;
    }

    private bool IsAtKeyword(string keyword, StringComparison comparison)
    {
        SkipSpace();
        int end = _position + keyword.Length;
        return string.Compare(text, _position, keyword, 0, keyword.Length, comparison) == 0
            && (end >= text.Length || !IsNameCharacter(text[end]));
    }

    private Match Match(Regex pattern, string expected)
    {
        SkipSpace();
        Match match = pattern.Match(text, _position);
        if (!match.Success)
        {
            throw Error($"expected {expected}{FoundText()}.");
        }

        _position += match.Length;
        return match;
    }

    private string FoundText() => IsAtEnd ? ", but the text ends" : $", but found '{text[_position]}'";

    private void SkipSpace()
    {
        while (_position < text.Length)
        {
            if (text[_position] == '#')
            {
                int lineEnd = text.AsSpan(_position).IndexOfAny('\n', '\r');
                _position = lineEnd < 0 ? text.Length : _position + lineEnd;
            }
            else if (text[_position] is ' ' or '\t' or '\r' or '\n' or '\uFEFF')
            {
                _position++;
            }
            else
            {
                return;
            }
        }
    }

    // Counts on from where it stopped, so that asking for every line of a long file stays quick.
    private void CountLines()
    {
        for (; _countedPosition < _position; _countedPosition++)
        {
            if (text[_countedPosition] == '\n')
            {
                _line++;
                _lineStart = _countedPosition + 1;
            }
        }
    }
}
