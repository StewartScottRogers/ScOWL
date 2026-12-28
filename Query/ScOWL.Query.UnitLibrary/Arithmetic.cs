using System.Globalization;
using ScOWL.Databases.Abstractions;
using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>Calculates with two terms of a block.</summary>
internal static class Arithmetic
{
    /// <summary>Works out a calculation, or gives null when it is an error. It throws when ScOWL cannot tell.</summary>
    internal static BoundTerm? Calculate(BoundTerm left, ArithmeticOperator operation, BoundTerm right)
    {
        if (FindKind(left) is not NumberKind leftKind || FindKind(right) is not NumberKind rightKind)
        {
            return null;
        }

        // Two whole numbers divided can leave a fraction.
        NumberKind widest = (NumberKind)Math.Max((int)leftKind, (int)rightKind);
        NumberKind kind = operation == ArithmeticOperator.Divide && widest == NumberKind.Whole ? NumberKind.Exact : widest;
        if (right.Shape is FixedShape { Term: Literal divisor } && operation == ArithmeticOperator.Divide && IsZero(divisor))
        {
            return null;
        }

        if (left.Shape is FixedShape { Term: Literal first } && right.Shape is FixedShape { Term: Literal second })
        {
            return BoundTerm.Of(Calculate(first, operation, second, kind));
        }

        ArithmeticOperand number = new(ReadOperand(left), operation, ReadOperand(right), kind);
        return new BoundTerm(new LiteralShape(DatatypeOf(kind), Language: null), [number]);
    }

    /// <summary>Lists what must not be zero for a value to be there.</summary>
    internal static IEnumerable<Operand> DivisorsOf(Operand operand)
    {
        if (operand is not ArithmeticOperand arithmetic)
        {
            return [];
        }

        IEnumerable<Operand> inner = DivisorsOf(arithmetic.Left).Concat(DivisorsOf(arithmetic.Right));
        bool canBeZero = arithmetic is { Operator: ArithmeticOperator.Divide, Right: not ValueOperand };
        return (canBeZero ? inner.Append(arithmetic.Right) : inner).Distinct();
    }

    /// <summary>Finds the datatype to calculate with among the ranges of a property, or null when none is a number.</summary>
    internal static string? NumberDatatypeAmong(IEnumerable<string> ranges)
    {
        const string Xsd = "http://www.w3.org/2001/XMLSchema#";
        return ranges
            .Where(range => range.StartsWith(Xsd, StringComparison.Ordinal))
            .Select(range => range[Xsd.Length..] switch
            {
                "integer" or "long" or "int" or "short" or "byte" => Vocabulary.XsdInteger,
                "nonNegativeInteger" or "positiveInteger" or "nonPositiveInteger" or "negativeInteger" => Vocabulary.XsdInteger,
                "unsignedLong" or "unsignedInt" or "unsignedShort" or "unsignedByte" => Vocabulary.XsdInteger,
                "decimal" => Vocabulary.XsdDecimal,
                "double" or "float" => Vocabulary.XsdDouble,
                _ => null,
            })
            .FirstOrDefault(datatype => datatype is not null);
    }

    private static NumberKind? FindKind(BoundTerm term)
    {
        (string? datatype, string? language) = term.Shape switch
        {
            LiteralShape literal => (literal.Datatype ?? (literal.Language is null ? term.NumberDatatype : null), literal.Language),
            FixedShape { Term: Literal literal } => (literal.Datatype, literal.Language),
            _ => (Vocabulary.XsdString, null),
        };
        if (datatype is null && language is null)
        {
            throw new QuestionException("ScOWL can calculate only with values that the ontology files call numbers. Give the property an rdfs:range, or its column an rr:datatype, of xsd:integer, xsd:decimal or xsd:double.");
        }

        return datatype switch
        {
            Vocabulary.XsdInteger => NumberKind.Whole,
            Vocabulary.XsdDecimal => NumberKind.Exact,
            Vocabulary.XsdDouble => NumberKind.Real,
            _ => null,
        };
    }

    private static string DatatypeOf(NumberKind kind) => kind switch
    {
        NumberKind.Whole => Vocabulary.XsdInteger,
        NumberKind.Exact => Vocabulary.XsdDecimal,
        _ => Vocabulary.XsdDouble,
    };

    private static Operand ReadOperand(BoundTerm term) =>
        term.Shape is FixedShape { Term: Literal literal } ? new ValueOperand(TermComparison.ToDatabaseValue(literal)) : term.Values[0];

    private static bool IsZero(Literal literal) => ToDouble(literal) == 0;

    private static double ToDouble(Literal literal) => Convert.ToDouble(TermComparison.ToDatabaseValue(literal), CultureInfo.InvariantCulture);

    private static decimal ToDecimal(Literal literal) => Convert.ToDecimal(TermComparison.ToDatabaseValue(literal), CultureInfo.InvariantCulture);

    private static Literal Calculate(Literal left, ArithmeticOperator operation, Literal right, NumberKind kind)
    {
        try
        {
            object result = kind == NumberKind.Real
                ? Calculate(ToDouble(left), operation, ToDouble(right))
                : Calculate(ToDecimal(left), operation, ToDecimal(right));
            return new Literal(TermShape.Write(result).Text, DatatypeOf(kind));
        }
        catch (OverflowException)
        {
            throw new QuestionException($"A calculation with {left} and {right} gives a number that is too large.");
        }
    }

    private static decimal Calculate(decimal left, ArithmeticOperator operation, decimal right) => operation switch
    {
        ArithmeticOperator.Add => left + right,
        ArithmeticOperator.Subtract => left - right,
        ArithmeticOperator.Multiply => left * right,
        ArithmeticOperator.Divide => left / right,
        _ => throw new NotSupportedException($"Unknown calculation {operation}."),
    };

    private static double Calculate(double left, ArithmeticOperator operation, double right) => operation switch
    {
        ArithmeticOperator.Add => left + right,
        ArithmeticOperator.Subtract => left - right,
        ArithmeticOperator.Multiply => left * right,
        ArithmeticOperator.Divide => left / right,
        _ => throw new NotSupportedException($"Unknown calculation {operation}."),
    };
}
