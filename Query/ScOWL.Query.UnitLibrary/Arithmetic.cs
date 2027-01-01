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
        return CreateNumber(number);
    }

    /// <summary>Takes the sign off a number, or gives null when the term is no number.</summary>
    internal static BoundTerm? RemoveSign(BoundTerm term) => (FindKind(term), term.Shape) switch
    {
        (null, _) => null,
        (NumberKind.Real, FixedShape { Term: Literal literal }) => CreateNumber(Math.Abs(ToDouble(literal)), NumberKind.Real),
        (NumberKind kind, FixedShape { Term: Literal literal }) => CreateNumber(Math.Abs(ToDecimal(literal)), kind),
        (NumberKind kind, _) => CreateNumber(new AbsoluteOperand(term.Values[0], kind)),
    };

    /// <summary>Rounds a number, or gives null when the term is no number. Halves go up, as the standard says, so -2.5 becomes -2.</summary>
    internal static BoundTerm? Round(BoundTerm term) => (FindKind(term), term.Shape) switch
    {
        (null, _) => null,
        (NumberKind.Whole, _) => term,
        (NumberKind.Real, FixedShape { Term: Literal literal }) => CreateNumber(Round(ToDouble(literal)), NumberKind.Real),
        (NumberKind kind, FixedShape { Term: Literal literal }) => CreateNumber(Round(ToDecimal(literal)), kind),
        (NumberKind kind, _) => CreateNumber(new RoundedOperand(term.Values[0], kind)),
    };

    /// <summary>Reads a whole number, or gives null when the term is anything else.</summary>
    internal static Operand? ReadWhole(BoundTerm term) => FindKind(term) == NumberKind.Whole ? ReadOperand(term) : null;

    /// <summary>Makes a number of the given kind from a value that the database gives as it is.</summary>
    internal static BoundTerm CreateNumber(Operand value, NumberKind kind) =>
        new(new LiteralShape(DatatypeOf(kind), Language: null), [value]);

    internal static BoundTerm CreateNumber(NumberOperand number) =>
        new(new LiteralShape(DatatypeOf(number.Kind), Language: null), [number]);

    /// <summary>
    /// Turns a fixed number into one that the database gives, so that it can share a slot with others of its datatype.
    /// Any other term stays as it is, and so does a number that would then be written in another way, such as 2.0.
    /// </summary>
    internal static BoundTerm AsNumberOf(BoundTerm term, IReadOnlySet<string> datatypes)
    {
        bool canChange = term.Shape is FixedShape { Term: Literal { Language: null } literal } && datatypes.Contains(literal.Datatype);
        if (!canChange || FindKind(term) is not NumberKind kind)
        {
            return term;
        }

        Literal fixedNumber = (Literal)((FixedShape)term.Shape).Term;
        object value = TermComparison.ToDatabaseValue(fixedNumber);
        bool isWrittenTheSame = TermShape.Write(value).Text == fixedNumber.Text && (kind != NumberKind.Whole || value is long);
        return isWrittenTheSame ? CreateNumber(new FixedNumberOperand(new ValueOperand(value), kind)) : term;
    }

    /// <summary>
    /// Turns a fixed number into one of the datatype of another number, so that the database can add the two.
    /// It stays as it is when that datatype cannot hold it, as xsd:integer cannot hold 0.5.
    /// </summary>
    internal static BoundTerm AsNumberToAdd(BoundTerm term, BoundTerm other)
    {
        if (term.Shape is not FixedShape { Term: Literal literal } || FindKind(term) is not NumberKind own)
        {
            return term;
        }

        NumberKind wanted = FindKind(other)!.Value;
        object? value = (wanted, TermComparison.ToDatabaseValue(literal)) switch
        {
            (NumberKind.Whole, long whole) when own == NumberKind.Whole => whole,
            (NumberKind.Exact, long or decimal) when own <= NumberKind.Exact => ToDecimal(literal),
            (NumberKind.Real, _) when double.IsFinite(ToDouble(literal)) => ToDouble(literal),
            _ => null,
        };
        return value is null
            ? term
            : new BoundTerm(other.Shape, [new FixedNumberOperand(new ValueOperand(value), wanted)]);
    }

    /// <summary>Tells whether a term is a number that the database gives, and of which ScOWL knows the kind.</summary>
    internal static bool IsNumberOfTheDatabase(BoundTerm term) =>
        term.Shape is LiteralShape { Language: null } shape && NumberDatatypes.GeneralOf(shape.Datatype ?? term.KnownDatatype) is not null;

    private static BoundTerm CreateNumber(object value, NumberKind kind) =>
        BoundTerm.Of(new Literal(TermShape.Write(value).Text, DatatypeOf(kind)));

    /// <summary>CEIL or FLOOR of a number from the question, which keeps its kind.</summary>
    internal static BoundTerm RoundTowards(Literal literal, NumberKind kind, bool isUp) => kind == NumberKind.Real
        ? CreateNumber(isUp ? Math.Ceiling(ToDouble(literal)) : Math.Floor(ToDouble(literal)), kind)
        : CreateNumber(isUp ? decimal.Ceiling(ToDecimal(literal)) : decimal.Floor(ToDecimal(literal)), kind);

    private static decimal Round(decimal number) => decimal.Floor(number) + (number - decimal.Floor(number) >= 0.5m ? 1 : 0);

    private static double Round(double number) => Math.Floor(number) + (number - Math.Floor(number) >= 0.5 ? 1 : 0);

    /// <summary>Finds a datatype that ScOWL can work with among the ranges of a property, or null when none is a number or a date.</summary>
    internal static string? DatatypeAmong(IEnumerable<string> ranges)
    {
        const string DateTimeStamp = "http://www.w3.org/2001/XMLSchema#dateTimeStamp";
        return ranges
            .Select(range => range switch
            {
                Vocabulary.XsdDate => Vocabulary.XsdDate,
                Vocabulary.XsdDateTime or DateTimeStamp => Vocabulary.XsdDateTime,
                _ => NumberDatatypes.GeneralOf(range),
            })
            .FirstOrDefault(datatype => datatype is not null);
    }

    internal static NumberKind? FindKind(BoundTerm term)
    {
        (string? datatype, string? language) = term.Shape switch
        {
            LiteralShape literal => (literal.Datatype ?? (literal.Language is null && TermComparison.IsNumeric(term.KnownDatatype) ? term.KnownDatatype : null), literal.Language),
            FixedShape { Term: Literal literal } => (literal.Datatype, literal.Language),
            _ => (Vocabulary.XsdString, null),
        };
        if (datatype is null && language is null)
        {
            throw new QuestionException("ScOWL can calculate only with values that the ontology files call numbers. Give the property an rdfs:range, or its column an rr:datatype, of xsd:integer, xsd:decimal or xsd:double.");
        }

        return NumberDatatypes.GeneralOf(datatype) switch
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
