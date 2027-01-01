using System.Globalization;
using System.Numerics;
using System.Text;
using ScOWL.Databases.Abstractions;
using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>Works out what an expression means in one block, where it is certain which variables have a value, and of which kind.</summary>
/// <param name="block">The block.</param>
/// <param name="absence">What holds where a group of EXISTS has no match. Only a FILTER can have EXISTS.</param>
internal sealed class ExpressionReader(PlanBlock block, Func<Group, Condition>? absence = null)
{
    // Each IF inside another multiplies the cases and what must hold for them. No useful question comes near these.
    private const int MostCases = 100;
    private const int LargestCondition = 10_000;

    /// <summary>Finds when an expression holds.</summary>
    internal Truth Judge(Expression expression) => expression switch
    {
        AndExpression and => Truth.And([.. and.Parts.Select(Judge)]),
        OrExpression or => Truth.Or([.. or.Parts.Select(Judge)]),
        NotExpression not => Judge(not.Part).Opposite(),
        ExistsExpression exists => JudgeAbsence(absence!(exists.Group)).Opposite(),
        ComparisonExpression comparison => JudgeValues([comparison.Left, comparison.Right], values => Compare(values[0], comparison.Operator, values[1])),
        FunctionExpression { Function: QuestionFunction.HasValue } bound => Truth.Of(Evaluate(bound.Arguments[0])[0].Value is not null),
        FunctionExpression { Function: QuestionFunction.Contains } text => JudgeValues(text.Arguments, values => Match(TextPlace.Anywhere, values)),
        FunctionExpression { Function: QuestionFunction.StartsWith } text => JudgeValues(text.Arguments, values => Match(TextPlace.Start, values)),
        FunctionExpression { Function: QuestionFunction.EndsWith } text => JudgeValues(text.Arguments, values => Match(TextPlace.End, values)),
        FunctionExpression { Function: QuestionFunction.Choose } choice => JudgeChoice(choice),
        FunctionExpression { Function: QuestionFunction.FirstValue } first => JudgeFirst(first),
        _ => JudgeValues([expression], values => JudgeValue(values[0])),
    };

    private Truth Compare(BoundTerm left, ComparisonOperator comparison, BoundTerm right)
    {
        Truth truth = TermComparison.Compare(left, comparison, right);

        // A comparison with a text is an error whatever the column holds, so the database is not asked.
        if (!Truth.IsNever(truth.Holds) || !Truth.IsNever(truth.Fails))
        {
            block.NoteComparison(left, right);
        }

        return truth;
    }

    // EXISTS is the opposite of finding no match, and is never an error.
    private static Truth JudgeAbsence(Condition none) => new(none, Truth.OppositeOf(none));

    /// <summary>Finds the values of an expression, and when it has each of them. There is at least one case.</summary>
    internal IReadOnlyList<Case> Evaluate(Expression expression) => expression switch
    {
        TermExpression { Term: Known known } => [new Case(Truth.Always, BoundTerm.Of(known.Term))],
        TermExpression { Term: Variable variable } => [new Case(Truth.Always, block.Find(variable.Name))],
        ArithmeticExpression arithmetic => WorkOut([arithmetic.Left, arithmetic.Right], values => Calculate(values[0], arithmetic.Operator, values[1])),
        FunctionExpression { Function: QuestionFunction.Choose } choice => Choose(choice),
        FunctionExpression { Function: QuestionFunction.FirstValue } first => TakeFirst(first),
        FunctionExpression { Function: >= QuestionFunction.Ceiling } conversion => WorkOut(conversion.Arguments, values => RoundOrCast(conversion.Function, values[0])),
        FunctionExpression { Function: not (QuestionFunction.HasValue or QuestionFunction.Contains or QuestionFunction.StartsWith or QuestionFunction.EndsWith) } function =>
            WorkOut(function.Arguments, values => [new Case(Truth.Always, Apply(function.Function, UseNumbersOf(function.Function, values)))]),
        _ => throw new QuestionException("ScOWL can use a comparison, or a function that gives true or false, only as a condition in FILTER or IF."),
    };

    private IReadOnlyList<Case> RoundOrCast(QuestionFunction function, BoundTerm value)
    {
        if (function != QuestionFunction.ToText)
        {
            // A column of texts that the ontology files call numbers is refused here too.
            block.UseAsNumbers(value);
        }

        IReadOnlyList<Case> cases = function is QuestionFunction.Ceiling or QuestionFunction.Floor
            ? Conversions.RoundTowards(value, isUp: function == QuestionFunction.Ceiling)
            : Conversions.Convert(value, function);

        // What was not refused and is a text, or may be one, must come from columns of texts.
        bool isText = value.Shape is LiteralShape { Language: null } shape && (shape.Datatype ?? value.KnownDatatype) is null or Vocabulary.XsdString;
        if (isText && cases.Any(found => found.Value is not null))
        {
            block.UseAsText(value.Values[0]);
        }

        return [.. cases.Select(found => found with { When = ThrowIfTooLarge(Here(found.When)) })];
    }

    // ABS and ROUND work on a number, and SUBSTR counts its places with numbers.
    private IReadOnlyList<BoundTerm> UseNumbersOf(QuestionFunction function, IReadOnlyList<BoundTerm> values)
    {
        if (function is QuestionFunction.Absolute or QuestionFunction.Round or QuestionFunction.Substring)
        {
            block.UseAsNumbers(function == QuestionFunction.Substring ? values.Skip(1) : values);
        }

        return values;
    }

    private static BoundTerm? Apply(QuestionFunction function, IReadOnlyList<BoundTerm> values) => function switch
    {
        QuestionFunction.LowerCase => ChangeCase(values[0], isUpper: false),
        QuestionFunction.UpperCase => ChangeCase(values[0], isUpper: true),
        QuestionFunction.PlainText => ReadPlainText(values[0]),
        QuestionFunction.Language => ReadLanguage(values[0]),
        QuestionFunction.Concatenate => Concatenate(values),
        QuestionFunction.TextLength => Measure(values[0]),
        QuestionFunction.Substring => TakePart(values),
        QuestionFunction.Replace => Replace(values),
        QuestionFunction.Absolute => Arithmetic.RemoveSign(values[0]),
        QuestionFunction.Round => Arithmetic.Round(values[0]),
        QuestionFunction.Year => ReadDatePart(values[0], DatePart.Year),
        QuestionFunction.Month => ReadDatePart(values[0], DatePart.Month),
        QuestionFunction.Day => ReadDatePart(values[0], DatePart.Day),
        _ => throw new NotSupportedException($"Unknown function {function}."),
    };

    /// <summary>Goes through every way in which all the expressions have a value, and finds when one of them is an error.</summary>
    private (List<(Condition When, IReadOnlyList<BoundTerm> Values)> Ways, Condition Errs) Combine(IReadOnlyList<Expression> expressions)
    {
        List<(Condition When, IReadOnlyList<BoundTerm> Values)> ways = [(Truth.Always, [])];
        List<Condition> errors = [];
        foreach (Expression expression in expressions)
        {
            IReadOnlyList<Case> cases = Evaluate(expression);
            List<(Condition When, IReadOnlyList<BoundTerm> Values)> next = [];
            foreach ((Condition before, IReadOnlyList<BoundTerm> values) in ways)
            {
                foreach (Case found in cases)
                {
                    Condition when = Truth.All([before, found.When]);
                    if (Truth.IsNever(when))
                    {
                        continue;
                    }

                    if (found.Value is null)
                    {
                        errors.Add(when);
                    }
                    else
                    {
                        next.Add((when, [.. values, found.Value]));
                    }
                }
            }

            ways = next;
            ThrowIfTooMany(ways.Count + errors.Count);
        }

        return (ways, Truth.Any(errors));
    }

    private IReadOnlyList<Case> WorkOut(IReadOnlyList<Expression> arguments, Func<IReadOnlyList<BoundTerm>, IReadOnlyList<Case>> work)
    {
        (List<(Condition When, IReadOnlyList<BoundTerm> Values)> ways, Condition errs) = Combine(arguments);
        return Tidy(ways
            .SelectMany(way => work(way.Values).Select(found => found with { When = Truth.All([way.When, found.When]) }))
            .Append(new Case(errs, null)));
    }

    private Truth JudgeValues(IReadOnlyList<Expression> arguments, Func<IReadOnlyList<BoundTerm>, Truth> judge)
    {
        (List<(Condition When, IReadOnlyList<BoundTerm> Values)> ways, Condition errs) = Combine(arguments);
        return Truth.Join([.. ways.Select(way => (way.When, judge(way.Values)))], canBeError: !Truth.IsNever(errs));
    }

    // Leaves out the cases that no row has, and puts all errors into one, which comes last.
    private static IReadOnlyList<Case> Tidy(IEnumerable<Case> cases)
    {
        Case[] possible = [.. cases.Where(found => !Truth.IsNever(found.When))];
        Case[] tidy = [.. possible.Where(found => found.Value is not null)];
        Condition errs = Truth.Any(possible.Where(found => found.Value is null).Select(found => found.When));
        tidy = Truth.IsNever(errs) && tidy.Length > 0 ? tidy : [.. tidy, new Case(errs, null)];
        ThrowIfTooMany(tidy.Length);
        return tidy;
    }

    private static void ThrowIfTooMany(int cases)
    {
        if (cases > MostCases)
        {
            throw new QuestionException($"IF, COALESCE and divisions give one expression more than {MostCases} different cases. Use fewer of them together.");
        }
    }

    private static Condition ThrowIfTooLarge(Condition condition) => QuerySize.Of(condition) <= LargestCondition
        ? condition
        : throw new QuestionException("The conditions in IF and COALESCE are too large. Put fewer of them inside each other.");

    // What the block already asks for needs no asking again, and what goes against it is true of no row.
    private Condition Here(Condition condition)
    {
        Condition[] parts = condition is AllOf all ? [.. all.Conditions] : [condition];
        return parts.Any(part => block.Conditions.Contains(Truth.OppositeOf(part)))
            ? Truth.Never
            : Truth.All(parts.Where(part => !block.Conditions.Contains(part)));
    }

    private IReadOnlyList<Case> Choose(FunctionExpression choice)
    {
        Truth truth = Judge(choice.Arguments[0]);
        Condition holds = ThrowIfTooLarge(Here(truth.Holds));
        Condition fails = ThrowIfTooLarge(Here(truth.Fails));
        return Tidy([.. ValuesWhere(holds, choice.Arguments[1]), .. ValuesWhere(fails, choice.Arguments[2]), new Case(truth.Errs(), null)]);
    }

    private IEnumerable<Case> ValuesWhere(Condition condition, Expression expression) => Truth.IsNever(condition)
        ? []
        : Evaluate(expression).Select(found => found with { When = Truth.All([condition, found.When]) });

    private IReadOnlyList<Case> TakeFirst(FunctionExpression function)
    {
        List<Case> cases = [];
        Condition rest = Truth.Always;
        foreach (Expression argument in function.Arguments)
        {
            Case[] found = [.. ValuesWhere(rest, argument)];
            cases.AddRange(found.Where(item => item.Value is not null));
            rest = ThrowIfTooLarge(Truth.Any(found.Where(item => item.Value is null).Select(item => item.When)));
        }

        return Tidy(cases.Append(new Case(rest, null)));
    }

    private Truth JudgeChoice(FunctionExpression choice)
    {
        Truth truth = Judge(choice.Arguments[0]);
        (Condition When, Expression Expression)[] branches = [(truth.Holds, choice.Arguments[1]), (truth.Fails, choice.Arguments[2])];
        return Join([.. branches.Where(branch => !Truth.IsNever(branch.When)).Select(branch => (branch.When, Judge(branch.Expression)))], truth.CanBeError);
    }

    private Truth JudgeFirst(FunctionExpression function)
    {
        List<(Condition When, Truth Truth)> parts = [];
        Condition rest = Truth.Always;
        foreach (Expression argument in function.Arguments.TakeWhile(_ => !Truth.IsNever(rest)))
        {
            Truth truth = Judge(argument);
            parts.Add((rest, truth with { CanBeError = false }));
            rest = ThrowIfTooLarge(Truth.All([rest, truth.Errs()]));
        }

        return Join(parts, canBeError: !Truth.IsNever(rest));
    }

    private static Truth Join(IReadOnlyList<(Condition When, Truth Truth)> parts, bool canBeError)
    {
        Truth joined = Truth.Join(parts, canBeError);
        ThrowIfTooLarge(joined.Holds);
        ThrowIfTooLarge(joined.Fails);
        return joined;
    }

    // Only a true or false can stand by itself as a condition. SPARQL also allows texts and numbers, which nobody means.
    private static Truth JudgeValue(BoundTerm value) => value switch
    {
        { Shape: LiteralShape { Datatype: Vocabulary.XsdBoolean } or FixedShape { Term: Literal { Datatype: Vocabulary.XsdBoolean } } } =>
            TermComparison.Compare(value, ComparisonOperator.Equal, BoundTerm.Of(new Literal("true", Vocabulary.XsdBoolean))),
        _ => throw new QuestionException("A value by itself is no condition, unless it is true or false. Compare it with something, such as FILTER(?total > 100)."),
    };

    // Dividing by zero is an error, and only a row can tell whether a divisor is zero.
    private IReadOnlyList<Case> Calculate(BoundTerm left, ArithmeticOperator operation, BoundTerm right)
    {
        BoundTerm? number = Arithmetic.Calculate(left, operation, right);
        if (number is not null)
        {
            block.UseAsNumbers(left, right);
        }

        if (number?.Values is not [ArithmeticOperand { Operator: ArithmeticOperator.Divide, Right: not ValueOperand and Operand divisor }])
        {
            return [new Case(Truth.Always, number)];
        }

        Comparison isZero = new(divisor, ComparisonOperator.Equal, new ValueOperand(0L));
        return [new Case(Here(Truth.OppositeOf(isZero)), number), new Case(Here(isZero), null)];
    }

    private static Truth Match(TextPlace place, IReadOnlyList<BoundTerm> values)
    {
        TextValue? whole = ReadText(values[0]);
        TextValue? part = ReadText(values[1]);
        bool canCompare = whole is not null && part is not null && (part.Language is null || part.Language == whole.Language);
        if (!canCompare)
        {
            return Truth.Error;
        }

        if (whole!.Fixed is string wholeText && part!.Fixed is string partText)
        {
            return Truth.Of(place switch
            {
                TextPlace.Start => wholeText.StartsWith(partText, StringComparison.Ordinal),
                TextPlace.End => wholeText.EndsWith(partText, StringComparison.Ordinal),
                _ => wholeText.Contains(partText, StringComparison.Ordinal),
            });
        }

        TextMatch match = new(place, whole.Operand, part!.Operand);
        return new Truth(match, new Not(match));
    }

    private static BoundTerm? ChangeCase(BoundTerm value, bool isUpper)
    {
        if (ReadText(value) is not TextValue text)
        {
            return null;
        }

        return text.Fixed is string known
            ? CreateText(isUpper ? known.ToUpperInvariant() : known.ToLowerInvariant(), text.Language)
            : CreateText(new LetterCaseOperand(text.Operand, isUpper), text.Language);
    }

    private static BoundTerm ReadPlainText(BoundTerm value) => value switch
    {
        { Shape: FixedShape { Term: Iri iri } } => CreateText(iri.Value, language: null),
        { Shape: FixedShape { Term: Literal literal } } => CreateText(literal.Text, language: null),
        _ when ReadText(value) is TextValue text => CreateText(new JoinedTextOperand([text.Operand]), language: null),
        _ => throw new QuestionException("ScOWL supports STR only for texts yet, not for things, numbers or dates."),
    };

    private static BoundTerm? ReadLanguage(BoundTerm value) => value.Shape switch
    {
        FixedShape { Term: Literal literal } => CreateText(literal.Language ?? string.Empty, language: null),
        LiteralShape shape => CreateText(shape.Language ?? string.Empty, language: null),
        _ => null,
    };

    private static BoundTerm? Concatenate(IReadOnlyList<BoundTerm> values)
    {
        TextValue?[] texts = [.. values.Select(ReadText)];
        if (texts.Any(text => text is null))
        {
            return null;
        }

        string?[] languages = [.. texts.Select(text => text!.Language).Distinct()];
        string? language = languages.Length == 1 ? languages[0] : null;
        return texts.All(text => text!.Fixed is not null)
            ? CreateText(string.Concat(texts.Select(text => text!.Fixed)), language)
            : CreateText(new JoinedTextOperand([.. texts.Select(text => text!.Operand)]), language);
    }

    private static BoundTerm? Measure(BoundTerm value) => ReadText(value) switch
    {
        null => null,
        { Fixed: string known } => BoundTerm.Of(new Literal(known.EnumerateRunes().Count().ToString(CultureInfo.InvariantCulture), Vocabulary.XsdInteger)),
        TextValue text => Arithmetic.CreateNumber(new TextLengthOperand(text.Operand)),
    };

    // The parser sees to it that the pattern and the replacement are plain texts of the question.
    private static BoundTerm? Replace(IReadOnlyList<BoundTerm> values)
    {
        TextValue? text = ReadText(values[0]);
        string pattern = ((Literal)((FixedShape)values[1].Shape).Term).Text;
        string replacement = ((Literal)((FixedShape)values[2].Shape).Term).Text;

        // A pattern that matches an empty text is an error (XPath and XQuery Functions and Operators, section 5.6.4).
        if (text is null || pattern.Length == 0)
        {
            return null;
        }

        return text.Fixed is string known
            ? CreateText(known.Replace(pattern, replacement, StringComparison.Ordinal), text.Language)
            : CreateText(new ReplacedTextOperand(text.Operand, new ValueOperand(pattern), new ValueOperand(replacement)), text.Language);
    }

    private static BoundTerm? TakePart(IReadOnlyList<BoundTerm> values)
    {
        TextValue? text = ReadText(values[0]);
        Operand?[] places = [.. values.Skip(1).Select(Arithmetic.ReadWhole)];
        if (text is null || places.Any(place => place is null))
        {
            return null;
        }

        BigInteger[] known = [.. places.OfType<ValueOperand>().Select(place => new BigInteger(Convert.ToDecimal(place.Value, CultureInfo.InvariantCulture)))];
        return text.Fixed is string letters && known.Length == places.Length
            ? CreateText(TakePart(letters, known[0], known.Length > 1 ? known[1] : null), text.Language)
            : CreateText(new SubstringOperand(text.Operand, places[0]!, places.ElementAtOrDefault(1)), text.Language);
    }

    private static string TakePart(string text, BigInteger start, BigInteger? length) => string.Concat(text
        .EnumerateRunes()
        .Where((_, index) => index + 1 >= start && (length is null || index + 1 < start + length)));

    private static BoundTerm? ReadDatePart(BoundTerm value, DatePart part)
    {
        if (value.Shape is FixedShape { Term: Literal { Datatype: Vocabulary.XsdDate or Vocabulary.XsdDateTime } literal })
        {
            const int DateLength = 10;
            string day = literal.Text[..Math.Min(DateLength, literal.Text.Length)];
            return DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date)
                ? BoundTerm.Of(new Literal(PartOf(date, part).ToString(CultureInfo.InvariantCulture), Vocabulary.XsdInteger))
                : null;
        }

        if (value.Shape is not LiteralShape { Language: null } shape)
        {
            return null;
        }

        return (shape.Datatype ?? value.KnownDatatype) switch
        {
            Vocabulary.XsdDate or Vocabulary.XsdDateTime => Arithmetic.CreateNumber(new DatePartOperand(value.Values[0], part)),
            null => throw new QuestionException("ScOWL can use YEAR, MONTH and DAY only with values that the ontology files call dates. Give the property an rdfs:range, or its column an rr:datatype, of xsd:date or xsd:dateTime."),
            _ => null,
        };
    }

    private static int PartOf(DateOnly date, DatePart part) => part switch
    {
        DatePart.Year => date.Year,
        DatePart.Month => date.Month,
        _ => date.Day,
    };

    // A column without a datatype in the mapping counts as a text here. A number or a thing does not, which is an error in SPARQL.
    private static TextValue? ReadText(BoundTerm value) => value switch
    {
        { Shape: FixedShape { Term: Literal { Datatype: Vocabulary.XsdString or Vocabulary.RdfLangString } literal } } =>
            new TextValue(new ValueOperand(literal.Text), literal.Language, literal.Text),
        { Shape: LiteralShape shape } when shape.Language is not null || shape.Datatype is null or Vocabulary.XsdString =>
            new TextValue(value.Values[0], shape.Language, Fixed: null),
        _ => null,
    };

    private static BoundTerm CreateText(string text, string? language) =>
        BoundTerm.Of(language is null ? new Literal(text) : new Literal(text, Vocabulary.RdfLangString, language));

    private static BoundTerm CreateText(Operand text, string? language) =>
        new(new LiteralShape(language is null ? Vocabulary.XsdString : null, language), [text]);

    /// <summary>A text, its language, and its letters when they are already known.</summary>
    private sealed record TextValue(Operand Operand, string? Language, string? Fixed);
}
