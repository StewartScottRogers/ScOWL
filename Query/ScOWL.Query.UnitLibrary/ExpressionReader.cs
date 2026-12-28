using ScOWL.Databases.Abstractions;
using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>Works out what an expression means in one block, where it is certain which variables have a value, and of which kind.</summary>
/// <param name="block">The block.</param>
internal sealed class ExpressionReader(PlanBlock block)
{
    /// <summary>Finds when an expression holds.</summary>
    internal Truth Judge(Expression expression) => expression switch
    {
        AndExpression and => Truth.And([.. and.Parts.Select(Judge)]),
        OrExpression or => Truth.Or([.. or.Parts.Select(Judge)]),
        NotExpression not => Judge(not.Part).Opposite(),
        ComparisonExpression comparison => Compare(comparison),
        FunctionExpression { Function: QuestionFunction.HasValue } bound => Truth.Of(Evaluate(bound.Arguments[0]) is not null),
        FunctionExpression { Function: QuestionFunction.Contains } text => Match(TextPlace.Anywhere, text),
        FunctionExpression { Function: QuestionFunction.StartsWith } text => Match(TextPlace.Start, text),
        FunctionExpression { Function: QuestionFunction.EndsWith } text => Match(TextPlace.End, text),
        _ => JudgeValue(expression),
    };

    /// <summary>Finds the value of an expression, or null when it has none here.</summary>
    internal BoundTerm? Evaluate(Expression expression) => expression switch
    {
        TermExpression { Term: Known known } => BoundTerm.Of(known.Term),
        TermExpression { Term: Variable variable } => block.Find(variable.Name),
        ArithmeticExpression arithmetic => Calculate(arithmetic),
        FunctionExpression { Function: QuestionFunction.LowerCase } text => ChangeCase(text, isUpper: false),
        FunctionExpression { Function: QuestionFunction.UpperCase } text => ChangeCase(text, isUpper: true),
        FunctionExpression { Function: QuestionFunction.PlainText } text => ReadPlainText(text),
        FunctionExpression { Function: QuestionFunction.Language } text => ReadLanguage(text),
        FunctionExpression { Function: QuestionFunction.Concatenate } texts => Concatenate(texts),
        _ => throw new QuestionException("ScOWL can use a comparison, or a function that gives true or false, only as a condition in FILTER."),
    };

    // Only a true or false can stand by itself as a condition. SPARQL also allows texts and numbers, which nobody means.
    private Truth JudgeValue(Expression expression) => Evaluate(expression) switch
    {
        null => Truth.Error,
        { Shape: LiteralShape { Datatype: Vocabulary.XsdBoolean } or FixedShape { Term: Literal { Datatype: Vocabulary.XsdBoolean } } } truth =>
            TermComparison.Compare(truth, ComparisonOperator.Equal, BoundTerm.Of(new Literal("true", Vocabulary.XsdBoolean))),
        _ => throw new QuestionException("A value by itself is no condition, unless it is true or false. Compare it with something, such as FILTER(?total > 100)."),
    };

    private Truth Compare(ComparisonExpression comparison)
    {
        BoundTerm? left = Evaluate(comparison.Left);
        BoundTerm? right = Evaluate(comparison.Right);
        if (left is null || right is null)
        {
            return Truth.Error;
        }

        // Dividing by zero gives NULL, which fits neither side of a comparison. But a thing differs from a number without
        // asking the database, so that must say itself that there is a number.
        Truth truth = TermComparison.Compare(left, comparison.Operator, right);
        return left.Values.Concat(right.Values)
            .SelectMany(Arithmetic.DivisorsOf)
            .Aggregate(truth, (sofar, divisor) => sofar.OnlyWhere(IsNotZero(divisor)));
    }

    /// <summary>Makes the condition that a divisor is not zero. NULL, from a division by zero inside it, does not fit it either.</summary>
    internal static Comparison IsNotZero(Operand divisor) => new(divisor, ComparisonOperator.NotEqual, new ValueOperand(0L));

    private BoundTerm? Calculate(ArithmeticExpression arithmetic)
    {
        BoundTerm? left = Evaluate(arithmetic.Left);
        BoundTerm? right = Evaluate(arithmetic.Right);
        return left is null || right is null ? null : Arithmetic.Calculate(left, arithmetic.Operator, right);
    }

    private Truth Match(TextPlace place, FunctionExpression function)
    {
        TextValue? whole = ReadText(function.Arguments[0]);
        TextValue? part = ReadText(function.Arguments[1]);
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

    private BoundTerm? ChangeCase(FunctionExpression function, bool isUpper)
    {
        if (ReadText(function.Arguments[0]) is not TextValue text)
        {
            return null;
        }

        return text.Fixed is string known
            ? CreateText(isUpper ? known.ToUpperInvariant() : known.ToLowerInvariant(), text.Language)
            : CreateText(new LetterCaseOperand(text.Operand, isUpper), text.Language);
    }

    private BoundTerm? ReadPlainText(FunctionExpression function)
    {
        Expression argument = function.Arguments[0];
        return Evaluate(argument) switch
        {
            null => null,
            { Shape: FixedShape { Term: Iri iri } } => CreateText(iri.Value, language: null),
            { Shape: FixedShape { Term: Literal literal } } => CreateText(literal.Text, language: null),
            _ when ReadText(argument) is TextValue text => CreateText(new JoinedTextOperand([text.Operand]), language: null),
            _ => throw new QuestionException("ScOWL supports STR only for texts yet, not for things, numbers or dates."),
        };
    }

    private BoundTerm? ReadLanguage(FunctionExpression function) => Evaluate(function.Arguments[0])?.Shape switch
    {
        FixedShape { Term: Literal literal } => CreateText(literal.Language ?? string.Empty, language: null),
        LiteralShape { Language: null, Datatype: not null } => ReadLanguageOfNumber(function.Arguments[0]),
        LiteralShape shape => CreateText(shape.Language ?? string.Empty, language: null),
        _ => null,
    };

    private BoundTerm ReadLanguageOfNumber(Expression argument) =>
        Evaluate(argument)!.Values.SelectMany(Arithmetic.DivisorsOf).Any(divisor => !block.Conditions.Contains(IsNotZero(divisor)))
            ? throw new QuestionException("ScOWL does not support LANG of a division.")
            : CreateText(string.Empty, language: null);

    private BoundTerm? Concatenate(FunctionExpression function)
    {
        TextValue?[] texts = [.. function.Arguments.Select(ReadText)];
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

    // A column without a datatype in the mapping counts as a text here. A number or a thing does not, which is an error in SPARQL.
    private TextValue? ReadText(Expression expression) => Evaluate(expression) switch
    {
        { Shape: FixedShape { Term: Literal { Datatype: Vocabulary.XsdString or Vocabulary.RdfLangString } literal } } =>
            new TextValue(new ValueOperand(literal.Text), literal.Language, literal.Text),
        { Shape: LiteralShape shape } term when shape.Language is not null || shape.Datatype is null or Vocabulary.XsdString =>
            new TextValue(term.Values[0], shape.Language, Fixed: null),
        _ => null,
    };

    private static BoundTerm CreateText(string text, string? language) =>
        BoundTerm.Of(language is null ? new Literal(text) : new Literal(text, Vocabulary.RdfLangString, language));

    private static BoundTerm CreateText(Operand text, string? language) =>
        new(new LiteralShape(language is null ? Vocabulary.XsdString : null, language), [text]);

    /// <summary>A text, its language, and its letters when they are already known.</summary>
    private sealed record TextValue(Operand Operand, string? Language, string? Fixed);
}
