using System.Globalization;
using System.Text.RegularExpressions;
using ScOWL.Databases.Abstractions;
using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>
/// CEIL, FLOOR (SPARQL 1.1, sections 17.4.4.3 and 17.4.4.4) and the conversions to XSD datatypes (section 17.5). A value
/// that cannot be converted gives no value. It throws when ScOWL cannot tell what the value would be on every database.
/// </summary>
internal static partial class Conversions
{
    // No number of a database reaches this, and every database can be sent it. What is larger is an infinity or, to
    // SQLite, no number at all: every text is larger than every number there.
    private const double LargerThanAnyNumber = 1e100;

    private static readonly IReadOnlyList<Case> s_none = [new Case(Truth.Always, null)];

    /// <summary>The name of a conversion, as a question writes it.</summary>
    internal static string NameOf(QuestionFunction function) => function switch
    {
        QuestionFunction.Ceiling => "CEIL",
        QuestionFunction.Floor => "FLOOR",
        QuestionFunction.ToInteger => "xsd:integer",
        QuestionFunction.ToDecimal => "xsd:decimal",
        QuestionFunction.ToDouble => "xsd:double",
        _ => "xsd:string",
    };

    /// <summary>CEIL or FLOOR of a number that <see cref="Arithmetic.FindKind"/> knows.</summary>
    internal static IReadOnlyList<Case> RoundTowards(BoundTerm term, bool isUp)
    {
        if (Arithmetic.FindKind(term) is not NumberKind kind)
        {
            return s_none;
        }

        if (term.Shape is FixedShape { Term: Literal literal })
        {
            return kind == NumberKind.Exact && ReadExact(literal.Text) is null
                ? throw Refuse(isUp ? QuestionFunction.Ceiling : QuestionFunction.Floor, "a number of more digits than it keeps")
                : [new Case(Truth.Always, Arithmetic.RoundTowards(literal, kind, isUp))];
        }

        // A column of whole numbers can hold 1.5, which its declared type does not prevent in every database.
        if (kind == NumberKind.Whole && term.Values[0] is ColumnOperand)
        {
            return OfWholeColumn(term.Values[0], Step(term.Values[0], NumberKind.Exact, isUp).Select(AsWhole));
        }

        Condition isNumber = IsNumber(term.Values[0], kind);
        IEnumerable<Case> cases = kind == NumberKind.Whole
            ? [new Case(Truth.Always, Arithmetic.CreateNumber(term.Values[0], kind))]
            : Step(term.Values[0], kind, isUp);
        return
        [
            .. cases.Select(found => found with { When = Truth.All([isNumber, found.When]) }),
            new Case(Truth.OppositeOf(isNumber), null),
        ];
    }

    /// <summary>Converts a value to a datatype.</summary>
    internal static IReadOnlyList<Case> Convert(BoundTerm term, QuestionFunction function)
    {
        if (term.Shape is FixedShape { Term: Literal literal })
        {
            return Fixed(literal, function);
        }

        if (term.Shape is not LiteralShape shape)
        {
            // Section 17.5: only a text can be made of an IRI.
            if (function != QuestionFunction.ToText)
            {
                return s_none;
            }

            return term.Shape is FixedShape { Term: Iri iri } ? Text(iri.Value) : throw Refuse(function, "a thing");
        }

        // A text with a language is none of the values that can be converted.
        if (shape.Language is not null)
        {
            return s_none;
        }

        string? datatype = shape.Datatype ?? term.KnownDatatype;
        string? number = NumberDatatypes.GeneralOf(datatype);
        if (function == QuestionFunction.ToText)
        {
            return datatype is null or Vocabulary.XsdString
                ? [new Case(Truth.Always, new BoundTerm(new LiteralShape(Vocabulary.XsdString, null), [new JoinedTextOperand([term.Values[0]])]))]
                : throw Refuse(function, number is null ? "a value that is no text" : "a number");
        }

        // Databases read a floating-point number in different ways, and not every one has INF and NaN.
        if (datatype == Vocabulary.XsdString && function != QuestionFunction.ToDouble)
        {
            return ReadNumber(term.Values[0], KindOf(function));
        }

        if (number is null)
        {
            return datatype switch
            {
                Vocabulary.XsdDate or Vocabulary.XsdDateTime => s_none,
                Vocabulary.XsdString => throw Refuse(function, "a text from the database"),
                null => throw Refuse(function, "a value whose datatype the ontology files do not say"),
                _ => throw Refuse(function, $"a value of the datatype <{datatype}>"),
            };
        }

        NumberKind from = Arithmetic.FindKind(term)!.Value;
        Operand value = term.Values[0];
        NumberKind target = KindOf(function);
        if (target == NumberKind.Exact && from == NumberKind.Real)
        {
            throw Refuse(function, "an xsd:double or xsd:float from the database");
        }

        if (target == NumberKind.Whole && from != NumberKind.Whole)
        {
            return Truncate(value, from);
        }

        if (target == NumberKind.Whole && value is ColumnOperand)
        {
            return OfWholeColumn(value, Truncate(value, NumberKind.Exact));
        }

        Condition isNumber = target == NumberKind.Whole
            ? Truth.All([Compare(value, ComparisonOperator.GreaterOrEqual, long.MinValue), Compare(value, ComparisonOperator.LessOrEqual, long.MaxValue)])
            : IsNumber(value, from);

        // A column is read as it is, which keeps every digit of it. The database must work out anything else in the new kind.
        Operand converted = from == target || (target == NumberKind.Exact && value is ColumnOperand)
            ? value
            : new ArithmeticOperand(value, ArithmeticOperator.Add, new ValueOperand(0L), target);
        BoundTerm result = converted is ColumnOperand
            ? new BoundTerm(new LiteralShape(DatatypeOf(target), null), [converted])
            : Arithmetic.CreateNumber((NumberOperand)converted);
        return [new Case(isNumber, result), new Case(Truth.OppositeOf(isNumber), null)];
    }

    private static IReadOnlyList<Case> ReadNumber(Operand text, NumberKind kind)
    {
        IsNumberText isNumber = new(text, kind);
        return [new Case(isNumber, Arithmetic.CreateNumber(new TextNumberOperand(text, kind))), new Case(Truth.OppositeOf(isNumber), null)];
    }

    // Toward zero: the floor of what is positive and the ceiling of what is negative. A number that no whole number of 64
    // bits can hold has no value, as XPath allows (FOCA0003): some databases would give the largest one instead.
    private static IReadOnlyList<Case> Truncate(Operand value, NumberKind kind)
    {
        Condition fits = Truth.All([Compare(value, ComparisonOperator.Greater, long.MinValue), Compare(value, ComparisonOperator.Less, long.MaxValue)]);
        Condition isNegative = Compare(value, ComparisonOperator.Less, 0L);
        IEnumerable<Case> cases = new[] { false, true }.SelectMany(isUp => Step(value, kind, isUp).Select(found => new Case(
            Truth.All([fits, isUp ? isNegative : Truth.OppositeOf(isNegative), found.When]),
            AsWhole(found).Value)));
        return [.. cases, new Case(Truth.OppositeOf(fits), null)];
    }

    private static Case AsWhole(Case found) =>
        found with { Value = Arithmetic.CreateNumber(new ArithmeticOperand(found.Value!.Values[0], ArithmeticOperator.Add, new ValueOperand(0L), NumberKind.Whole)) };

    // A whole number is taken as it is, which keeps every digit of it. Only another one is worked out.
    private static IReadOnlyList<Case> OfWholeColumn(Operand value, IEnumerable<Case> otherwise)
    {
        Condition fits = Truth.All([Compare(value, ComparisonOperator.GreaterOrEqual, long.MinValue), Compare(value, ComparisonOperator.LessOrEqual, long.MaxValue)]);
        IsWholeNumber isWhole = new(value);
        return
        [
            new Case(Truth.All([fits, isWhole]), Arithmetic.CreateNumber(value, NumberKind.Whole)),
            .. otherwise.Select(found => found with { When = Truth.All([fits, Truth.OppositeOf(isWhole), found.When]) }),
            new Case(Truth.OppositeOf(fits), null),
        ];
    }

    // The nearest whole number, and one step back where that went the wrong way.
    private static IEnumerable<Case> Step(Operand value, NumberKind kind, bool isUp)
    {
        RoundedOperand nearest = new(value, kind);
        Comparison isWrong = new(nearest, isUp ? ComparisonOperator.Less : ComparisonOperator.Greater, value);
        ArithmeticOperand next = new(nearest, isUp ? ArithmeticOperator.Add : ArithmeticOperator.Subtract, new ValueOperand(1L), kind);
        return [new Case(isWrong, Arithmetic.CreateNumber(next)), new Case(Truth.OppositeOf(isWrong), Arithmetic.CreateNumber(nearest))];
    }

    // True of every number, and false of a text that SQLite keeps in a column of numbers, which CAST would make 0 of. Only
    // an infinity is as large as the limit, and that one is still equal to itself as a number.
    private static Condition IsNumber(Operand value, NumberKind kind)
    {
        if (value is not ColumnOperand)
        {
            return Truth.Always;
        }

        Condition isSmall = Compare(value, ComparisonOperator.LessOrEqual, LargerThanAnyNumber);
        return kind != NumberKind.Real
            ? isSmall
            : Truth.Any([isSmall, new Comparison(new ArithmeticOperand(value, ArithmeticOperator.Add, new ValueOperand(0L), kind), ComparisonOperator.Equal, value)]);
    }

    private static Comparison Compare(Operand left, ComparisonOperator comparison, object right) => new(left, comparison, new ValueOperand(right));

    // A value from the question is converted here, by the rules of XPath and XQuery Functions and Operators, section 19.
    private static IReadOnlyList<Case> Fixed(Literal literal, QuestionFunction function)
    {
        if (literal.Language is not null)
        {
            return s_none;
        }

        string? number = NumberDatatypes.GeneralOf(literal.Datatype);
        if (function == QuestionFunction.ToText)
        {
            return literal.Datatype switch
            {
                Vocabulary.XsdString => Text(literal.Text),
                Vocabulary.XsdBoolean when ReadTruth(literal.Text) is bool truth => Text(truth ? "true" : "false"),
                Vocabulary.XsdBoolean => s_none,
                _ => throw Refuse(function, number is null ? "a value that is no text" : "a number"),
            };
        }

        string text = literal.Text.Trim(' ', '\t', '\r', '\n');
        string? source = literal.Datatype switch
        {
            // A text must look like the number that it is to become.
            Vocabulary.XsdString => DatatypeOf(KindOf(function)),
            Vocabulary.XsdBoolean => Vocabulary.XsdBoolean,
            Vocabulary.XsdDate or Vocabulary.XsdDateTime => null,
            _ => number ?? throw Refuse(function, $"a value of the datatype <{literal.Datatype}>"),
        };
        if (source == Vocabulary.XsdBoolean)
        {
            return ReadTruth(text) is bool truth ? Number(truth ? 1m : 0m, function) : s_none;
        }

        bool isNumber = source switch
        {
            Vocabulary.XsdInteger => WholePattern().IsMatch(text),
            Vocabulary.XsdDecimal => ExactPattern().IsMatch(text),
            Vocabulary.XsdDouble => RealPattern().IsMatch(text),
            _ => false,
        };
        if (!isNumber)
        {
            return s_none;
        }

        if (source == Vocabulary.XsdDouble)
        {
            if (function == QuestionFunction.ToDecimal)
            {
                throw Refuse(function, "an xsd:double or xsd:float");
            }

            bool isFinite = double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double real) && double.IsFinite(real);
            if (!isFinite)
            {
                throw Refuse(function, "INF, NaN or a number that is too large for an xsd:double");
            }

            return function switch
            {
                QuestionFunction.ToDouble => Real(real),
                _ when real > long.MinValue && real < long.MaxValue => Number((decimal)Math.Truncate(real), function),
                _ => s_none,
            };
        }

        return ReadExact(text) is decimal exact ? Number(exact, function) : s_none;
    }

    // Digits that a decimal cannot hold would be rounded away, which gives another number: 0 for a very small one.
    private static decimal? ReadExact(string text)
    {
        const int MostDigits = 28;
        string[] parts = text.TrimStart('+', '-').Split('.');
        int digits = parts[0].TrimStart('0').Length + (parts.Length > 1 ? parts[1].TrimEnd('0').Length : 0);
        return digits <= MostDigits && decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal exact)
            ? exact
            : null;
    }

    private static IReadOnlyList<Case> Number(decimal number, QuestionFunction function) => function switch
    {
        QuestionFunction.ToDouble => Real((double)number),
        QuestionFunction.ToDecimal => Value(number, Vocabulary.XsdDecimal),
        QuestionFunction.ToInteger when decimal.Truncate(number) is >= long.MinValue and <= long.MaxValue => Value((long)number, Vocabulary.XsdInteger),
        _ => s_none,
    };

    private static IReadOnlyList<Case> Real(double number) => Value(number, Vocabulary.XsdDouble);

    private static IReadOnlyList<Case> Value(object value, string datatype) =>
        [new Case(Truth.Always, BoundTerm.Of(new Literal(TermShape.Write(value).Text, datatype)))];

    private static IReadOnlyList<Case> Text(string text) => [new Case(Truth.Always, BoundTerm.Of(new Literal(text)))];

    private static bool? ReadTruth(string text) => text switch
    {
        "true" or "1" => true,
        "false" or "0" => false,
        _ => null,
    };

    private static NumberKind KindOf(QuestionFunction function) => function switch
    {
        QuestionFunction.ToInteger => NumberKind.Whole,
        QuestionFunction.ToDouble => NumberKind.Real,
        _ => NumberKind.Exact,
    };

    private static string DatatypeOf(NumberKind kind) => kind switch
    {
        NumberKind.Whole => Vocabulary.XsdInteger,
        NumberKind.Exact => Vocabulary.XsdDecimal,
        _ => Vocabulary.XsdDouble,
    };

    private static QuestionException Refuse(QuestionFunction function, string value) =>
        new($"ScOWL cannot use {NameOf(function)} with {value} yet.");

    [GeneratedRegex(@"\A[+-]?[0-9]+\z")]
    private static partial Regex WholePattern();

    [GeneratedRegex(@"\A[+-]?([0-9]+(\.[0-9]*)?|\.[0-9]+)\z")]
    private static partial Regex ExactPattern();

    [GeneratedRegex(@"\A([+-]?(([0-9]+(\.[0-9]*)?|\.[0-9]+)([eE][+-]?[0-9]+)?|INF)|NaN)\z")]
    private static partial Regex RealPattern();
}
