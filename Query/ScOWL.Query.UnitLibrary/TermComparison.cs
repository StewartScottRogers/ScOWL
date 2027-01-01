using System.Globalization;
using ScOWL.Databases.Abstractions;
using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>Works out when two terms of a block compare as asked.</summary>
internal static class TermComparison
{
    internal static bool IsNumeric(string? datatype) => NumberDatatypes.GeneralOf(datatype) is not null;

    /// <summary>Tells whether a term is known to be a number.</summary>
    internal static bool IsNumber(BoundTerm term) => term.Shape switch
    {
        LiteralShape { Language: null } literal => IsNumeric(literal.Datatype ?? term.KnownDatatype),
        FixedShape { Term: Literal { Language: null } literal } => IsNumeric(literal.Datatype),
        _ => false,
    };

    internal static Truth Compare(BoundTerm left, ComparisonOperator comparison, BoundTerm right) => (left.Shape, right.Shape) switch
    {
        (FixedShape first, FixedShape second) => CompareFixed(first.Term, comparison, second.Term),
        (_, FixedShape second) => CompareWithFixed(left, comparison, second.Term),
        (FixedShape first, _) => CompareWithFixed(right, Mirror(comparison), first.Term),
        (LiteralShape first, LiteralShape second) => AreComparable(first, second.Datatype, second.Language)
            ? CompareValues(left.Values[0], comparison, right.Values[0], AreMoments(first.Datatype, second.Datatype))
            : Truth.Error,
        (IriShape first, IriShape second) => CompareIris(left, first, comparison, right, second),
        _ => CompareDifferentKinds(comparison),
    };

    /// <summary>
    /// Tells whether two terms can be the same one, as they must be to stand for one variable. The numbers 1 and 1.0 are
    /// equal, but they are not the same term.
    /// </summary>
    internal static bool CanBeSame(BoundTerm first, BoundTerm second) =>
        DatatypeOf(first) is not string firstDatatype || DatatypeOf(second) is not string secondDatatype || firstDatatype == secondDatatype;

    private static string? DatatypeOf(BoundTerm term) => term.Shape switch
    {
        LiteralShape { Language: null } literal => literal.Datatype,
        FixedShape { Term: Literal { Language: null } literal } => literal.Datatype,
        _ => null,
    };

    // A column without a datatype or language in the mapping can hold anything, so let the database compare.
    internal static bool AreComparable(LiteralShape shape, string? datatype, string? language)
    {
        if (shape.Language != language)
        {
            return false;
        }

        bool isEitherOpen = shape.Datatype is null || datatype is null;
        bool areBothNumbers = IsNumeric(shape.Datatype) && IsNumeric(datatype);
        return language is not null || isEitherOpen || areBothNumbers || shape.Datatype == datatype;
    }

    /// <summary>Tells whether two values that can be compared are dates with a time. One of them can have no datatype.</summary>
    internal static bool AreMoments(string? firstDatatype, string? secondDatatype) =>
        firstDatatype == Vocabulary.XsdDateTime || secondDatatype == Vocabulary.XsdDateTime;

    internal static object ToDatabaseValue(Literal literal)
    {
        const NumberStyles Style = NumberStyles.Float;
        CultureInfo culture = CultureInfo.InvariantCulture;
        return (NumberDatatypes.GeneralOf(literal.Datatype) ?? literal.Datatype) switch
        {
            Vocabulary.XsdInteger when long.TryParse(literal.Text, Style, culture, out long whole) => whole,
            Vocabulary.XsdInteger or Vocabulary.XsdDecimal when decimal.TryParse(literal.Text, Style, culture, out decimal exact) => exact,
            Vocabulary.XsdDouble when double.TryParse(literal.Text, Style, culture, out double real) => real,
            Vocabulary.XsdInteger or Vocabulary.XsdDecimal or Vocabulary.XsdDouble => throw new QuestionException($"{literal} is not a number that ScOWL can use."),
            Vocabulary.XsdBoolean => literal.Text is "true" or "1",
            _ => literal.Text,
        };
    }

    /// <summary>Puts fixed terms in order: things before values, and numbers by their size.</summary>
    internal static int CompareForOrder(RdfTerm first, RdfTerm second)
    {
        if (first is Literal firstLiteral && second is Literal secondLiteral)
        {
            bool isFirstNumber = IsNumeric(firstLiteral.Datatype);
            bool isSecondNumber = IsNumeric(secondLiteral.Datatype);
            return isFirstNumber && isSecondNumber
                ? CompareValues(firstLiteral, secondLiteral)
                : (isSecondNumber.CompareTo(isFirstNumber), string.CompareOrdinal(firstLiteral.Text, secondLiteral.Text)) switch
                {
                    (0, int byText) => byText,
                    (int byKind, _) => byKind,
                };
        }

        int kind = (first is Literal).CompareTo(second is Literal);
        return kind != 0 ? kind : string.CompareOrdinal(first.ToString(), second.ToString());
    }

    private static Truth CompareFixed(RdfTerm left, ComparisonOperator comparison, RdfTerm right)
    {
        if (left is Literal first && right is Literal second)
        {
            return AreComparable(new LiteralShape(first.Datatype, first.Language), second.Datatype, second.Language)
                ? Truth.Of(Fits(CompareValues(first, second), comparison))
                : Truth.Error;
        }

        return left == right && comparison is ComparisonOperator.Equal or ComparisonOperator.NotEqual
            ? Truth.Of(comparison == ComparisonOperator.Equal)
            : CompareDifferentKinds(comparison);
    }

    private static int CompareValues(Literal left, Literal right) => (ToDatabaseValue(left), ToDatabaseValue(right)) switch
    {
        (string first, string second) => string.CompareOrdinal(first, second),
        (bool first, bool second) => first.CompareTo(second),
        (object first, object second) when first is double || second is double =>
            Convert.ToDouble(first, CultureInfo.InvariantCulture).CompareTo(Convert.ToDouble(second, CultureInfo.InvariantCulture)),
        (object first, object second) =>
            Convert.ToDecimal(first, CultureInfo.InvariantCulture).CompareTo(Convert.ToDecimal(second, CultureInfo.InvariantCulture)),
    };

    private static bool Fits(int order, ComparisonOperator comparison) => comparison switch
    {
        ComparisonOperator.Equal => order == 0,
        ComparisonOperator.NotEqual => order != 0,
        ComparisonOperator.Less => order < 0,
        ComparisonOperator.LessOrEqual => order <= 0,
        ComparisonOperator.Greater => order > 0,
        ComparisonOperator.GreaterOrEqual => order >= 0,
        _ => throw new NotSupportedException($"Unknown operator {comparison}."),
    };

    private static Truth CompareWithFixed(BoundTerm left, ComparisonOperator comparison, RdfTerm right)
    {
        switch (left.Shape, right)
        {
            case (LiteralShape shape, Literal literal):
                return AreComparable(shape, literal.Datatype, literal.Language)
                    ? CompareValues(left.Values[0], comparison, new ValueOperand(ToDatabaseValue(literal)), AreMoments(shape.Datatype, literal.Datatype))
                    : Truth.Error;
            case (IriShape shape, Iri iri) when shape.Template.Match(iri.Value) is IReadOnlyList<string> values:
                return CompareParts(left.Values, comparison, [.. values.Select(value => new ValueOperand(value))], areKeys: true);
            default:
                return CompareDifferentKinds(comparison);
        }
    }

    private static Truth CompareIris(BoundTerm left, IriShape leftShape, ComparisonOperator comparison, BoundTerm right, IriShape rightShape)
    {
        if (leftShape.Template.NeverMeets(rightShape.Template))
        {
            return CompareDifferentKinds(comparison);
        }

        return leftShape.Template.HasSameShapeAs(rightShape.Template)
            ? CompareParts(left.Values, comparison, right.Values, areKeys: false)
            : throw new QuestionException($"ScOWL cannot compare things made by the templates '{leftShape.Template}' and '{rightShape.Template}' yet.");
    }

    // Two IRIs of one template are the same when each part is, and one of them is never less than the other.
    private static Truth CompareParts(IReadOnlyList<Operand> left, ComparisonOperator comparison, IReadOnlyList<Operand> right, bool areKeys)
    {
        Truth areEqual = Truth.And([.. left.Zip(right, (first, second) => CompareValues(first, ComparisonOperator.Equal, second, areKeys: areKeys))]);
        return comparison switch
        {
            ComparisonOperator.Equal => areEqual,
            ComparisonOperator.NotEqual => areEqual.Opposite(),
            _ => Truth.Error,
        };
    }

    private static Truth CompareDifferentKinds(ComparisonOperator comparison) => comparison switch
    {
        ComparisonOperator.Equal => Truth.Of(false),
        ComparisonOperator.NotEqual => Truth.Of(true),
        _ => Truth.Error,
    };

    private static Truth CompareValues(Operand left, ComparisonOperator comparison, Operand right, bool areMoments = false, bool areKeys = false) =>
        new(new Comparison(left, comparison, right, areMoments, areKeys), new Comparison(left, OppositeOf(comparison), right, areMoments, areKeys));

    internal static ComparisonOperator OppositeOf(ComparisonOperator comparison) => comparison switch
    {
        ComparisonOperator.Equal => ComparisonOperator.NotEqual,
        ComparisonOperator.NotEqual => ComparisonOperator.Equal,
        ComparisonOperator.Less => ComparisonOperator.GreaterOrEqual,
        ComparisonOperator.LessOrEqual => ComparisonOperator.Greater,
        ComparisonOperator.Greater => ComparisonOperator.LessOrEqual,
        ComparisonOperator.GreaterOrEqual => ComparisonOperator.Less,
        _ => throw new NotSupportedException($"Unknown operator {comparison}."),
    };

    private static ComparisonOperator Mirror(ComparisonOperator comparison) => comparison switch
    {
        ComparisonOperator.Less => ComparisonOperator.Greater,
        ComparisonOperator.LessOrEqual => ComparisonOperator.GreaterOrEqual,
        ComparisonOperator.Greater => ComparisonOperator.Less,
        ComparisonOperator.GreaterOrEqual => ComparisonOperator.LessOrEqual,
        _ => comparison,
    };
}
