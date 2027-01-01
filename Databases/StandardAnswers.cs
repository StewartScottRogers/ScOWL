using System.Globalization;
using ScOWL.Databases.Abstractions;
using ScOWL.Query;
using ScOWL.Rdf;
using Match = System.Collections.Immutable.ImmutableSortedDictionary<string, ScOWL.Rdf.RdfTerm>;

namespace ScOWL.Databases;

/// <summary>
/// Answers questions from a list of statements, by following section 18 of the SPARQL 1.1 standard word for word:
/// inner groups first, with no thought for speed. It shares no code with the planner, so the two can check each other.
/// </summary>
internal sealed class StandardAnswers(IReadOnlyList<Triple> triples)
{
    private static readonly Match Nothing = Match.Empty;
    private static readonly TermExpression One = new(new Known(new Literal("1", Vocabulary.XsdInteger)));
    private int _middles;

    internal IEnumerable<Match> Answer(Group group) => Answer(group, Nothing).Where(match => group.Filters.All(filter => Holds(filter, match)));

    // Without the group's own filters, because those of an OPTIONAL group also see the match it is added to.
    private List<Match> Answer(Group group, Match @fixed)
    {
        List<Match> matches = [Nothing];
        foreach (GroupElement element in group.Elements)
        {
            matches = element switch
            {
                Pattern pattern => Join(matches, Find(pattern, @fixed)),
                PathPattern path => Join(matches, Follow(path.Subject, path.Path, path.Object, @fixed)),
                Alternatives alternatives => Join(matches, [.. alternatives.Branches.SelectMany(branch => AnswerWithFilters(branch, @fixed))]),
                Assignment assignment => [.. matches.Select(match => ValueOf(assignment.Value, match.SetItems(@fixed)) is RdfTerm value ? match.SetItem(assignment.Variable, value) : match)],
                Minus minus => TakeAway(matches, [.. AnswerWithFilters(minus.Group, @fixed)]),
                Optional optional => AddWhereItFits(matches, optional.Group, @fixed),
                ValueList values => Join(matches, RowsOf(values, @fixed)),
                _ => throw new NotSupportedException(),
            };
        }

        return matches;
    }

    private IEnumerable<Match> AnswerWithFilters(Group group, Match @fixed) =>
        Answer(group, @fixed).Where(match => group.Filters.All(filter => Holds(filter, match.SetItems(@fixed))));

    private List<Match> AddWhereItFits(List<Match> matches, Group group, Match @fixed)
    {
        List<Match> additions = Answer(group, @fixed);
        return matches
            .SelectMany(match =>
            {
                Match[] extended = Join([match], additions)
                    .Where(joined => group.Filters.All(filter => Holds(filter, joined.SetItems(@fixed))))
                    .ToArray();
                return extended.Length > 0 ? extended : [match];
            })
            .ToList();
    }

    // Section 18.5: a match stays unless another one shares a variable with it and has the same value for all they share.
    private static List<Match> TakeAway(List<Match> matches, List<Match> others) =>
        [.. matches.Where(match => !others.Any(other => other.Keys.Any(match.ContainsKey) && Join([match], [other]).Count > 0))];

    // Section 10.2: UNDEF gives no value. Repeated rows stay.
    private static List<Match> RowsOf(ValueList values, Match @fixed) =>
    [
        .. values.Rows
            .Select(row => values.Names.Zip(row).Where(cell => cell.Second is not null).ToArray())
            .Where(cells => cells.All(cell => !@fixed.TryGetValue(cell.First, out RdfTerm? other) || other == cell.Second))
            .Select(cells => cells.Where(cell => !@fixed.ContainsKey(cell.First)).Aggregate(Nothing, (match, cell) => match.SetItem(cell.First, cell.Second!))),
    ];

    private static List<Match> Join(List<Match> left, List<Match> right) =>
    [
        .. left.SelectMany(first => right
            .Where(second => second.All(pair => !first.TryGetValue(pair.Key, out RdfTerm? other) || other == pair.Value))
            .Select(second => first.SetItems(second))),
    ];

    // Section 18.4: a link is a statement, ^ swaps the ends, | gives the matches of both sides, and / joins on a variable
    // that is then taken out again. No match is merged with an equal one.
    private List<Match> Follow(QuestionTerm subject, StandardPath path, QuestionTerm value, Match @fixed)
    {
        switch (path)
        {
            case StandardLink link:
                return Find(new Pattern(subject, link.Property, value), @fixed);
            case StandardInverse inverse:
                return Follow(value, inverse.Path, subject, @fixed);
            case StandardAlternative either:
                return [.. Follow(subject, either.Left, value, @fixed), .. Follow(subject, either.Right, value, @fixed)];
            case StandardSequence sequence:
                Variable middle = new($"middle {++_middles}");
                return
                [
                    .. Join(Follow(subject, sequence.First, middle, @fixed), Follow(middle, sequence.Second, value, @fixed))
                        .Select(match => match.Remove(middle.Name)),
                ];
            default:
                throw new NotSupportedException();
        }
    }

    private List<Match> Find(Pattern pattern, Match @fixed)
    {
        List<Match> found = [];
        foreach (Triple triple in triples.Where(triple => triple.Predicate.Value == pattern.Predicate))
        {
            Match? match = Fit(pattern.Subject, triple.Subject, Nothing, @fixed);
            match = match is null ? null : Fit(pattern.Object, triple.Object, match, @fixed);
            if (match is not null)
            {
                found.Add(match);
            }
        }

        return found;
    }

    private static Match? Fit(QuestionTerm wanted, RdfTerm term, Match match, Match @fixed)
    {
        RdfTerm? known = wanted switch
        {
            Known constant => constant.Term,
            Variable variable => @fixed.GetValueOrDefault(variable.Name) ?? match.GetValueOrDefault(variable.Name),
            _ => throw new NotSupportedException(),
        };
        if (known is not null)
        {
            return known == term ? match : null;
        }

        return match.SetItem(((Variable)wanted).Name, term);
    }

    private bool Holds(MatchCondition condition, Match match)
    {
        if (condition is NotExists absent)
        {
            return !AnswerWithFilters(absent.Group, match).Any();
        }

        return IsTrue(Decide(((Filter)condition).Expression, match), match) == true;
    }

    // Section 18.6: EXISTS is answered with the match's values in place of its variables. Its result then stands for it.
    private Expression Decide(Expression expression, Match match) => expression switch
    {
        ExistsExpression exists => new ComparisonExpression(One, AnswerWithFilters(exists.Group, match).Any() ? ComparisonOperator.Equal : ComparisonOperator.NotEqual, One),
        NotExpression not => new NotExpression(Decide(not.Part, match)),
        AndExpression and => new AndExpression([.. and.Parts.Select(part => Decide(part, match))]),
        OrExpression or => new OrExpression([.. or.Parts.Select(part => Decide(part, match))]),
        _ => expression,
    };

    // Section 17.2: null stands for an error. "True or error" is true, "false and error" is false, and "not error" is an error.
    private static bool? IsTrue(Expression expression, Match match)
    {
        switch (expression)
        {
            case OrExpression or:
                bool?[] choices = [.. or.Parts.Select(part => IsTrue(part, match))];
                return choices.Contains(true) ? true : choices.Contains(null) ? null : false;
            case AndExpression and:
                bool?[] needs = [.. and.Parts.Select(part => IsTrue(part, match))];
                return needs.Contains(false) ? false : needs.Contains(null) ? null : true;
            case NotExpression not:
                return !IsTrue(not.Part, match);
            case ComparisonExpression comparison:
                return ValueOf(comparison.Left, match) is RdfTerm left && ValueOf(comparison.Right, match) is RdfTerm right
                    ? Compare(left, comparison.Operator, right)
                    : null;
            case FunctionExpression { Function: QuestionFunction.HasValue } bound:
                return ValueOf(bound.Arguments[0], match) is not null;
            case FunctionExpression { Function: QuestionFunction.Choose or QuestionFunction.FirstValue }:
                return ValueOf(expression, match) is Literal { Datatype: Vocabulary.XsdBoolean } truth ? truth.Text == "true" : null;
            case FunctionExpression text:
                return TextOf(text.Arguments[0], match) is (string whole, string wholeLanguage)
                    && TextOf(text.Arguments[1], match) is (string part2, string partLanguage)
                    && (partLanguage.Length == 0 || partLanguage == wholeLanguage)
                    ? text.Function switch
                    {
                        QuestionFunction.Contains => whole.Contains(part2, StringComparison.Ordinal),
                        QuestionFunction.StartsWith => whole.StartsWith(part2, StringComparison.Ordinal),
                        QuestionFunction.EndsWith => whole.EndsWith(part2, StringComparison.Ordinal),
                        _ => throw new NotSupportedException(),
                    }
                    : null;
            default:
                throw new NotSupportedException();
        }
    }

    // Null stands for an error or for no value, which SPARQL treats alike here.
    private static RdfTerm? ValueOf(Expression expression, Match match)
    {
        switch (expression)
        {
            case TermExpression { Term: Known known }:
                return known.Term;
            case TermExpression { Term: Variable variable }:
                return match.GetValueOrDefault(variable.Name);
            case ArithmeticExpression arithmetic:
                return ValueOf(arithmetic.Left, match) is Literal left && ValueOf(arithmetic.Right, match) is Literal right ? Calculate(left, arithmetic.Operator, right) : null;
            case FunctionExpression { Function: QuestionFunction.PlainText } text:
                return ValueOf(text.Arguments[0], match) switch
                {
                    Iri iri => new Literal(iri.Value),
                    Literal literal => new Literal(literal.Text),
                    _ => null,
                };
            case FunctionExpression { Function: QuestionFunction.Language } text:
                return ValueOf(text.Arguments[0], match) is Literal value ? new Literal(value.Language ?? string.Empty) : null;
            case FunctionExpression { Function: QuestionFunction.LowerCase } text:
                return TextOf(text.Arguments[0], match) is (string small, string smallLanguage) ? CreateText(small.ToLowerInvariant(), smallLanguage) : null;
            case FunctionExpression { Function: QuestionFunction.UpperCase } text:
                return TextOf(text.Arguments[0], match) is (string large, string largeLanguage) ? CreateText(large.ToUpperInvariant(), largeLanguage) : null;
            case FunctionExpression { Function: QuestionFunction.Concatenate } texts:
                (string Text, string Language)?[] parts = [.. texts.Arguments.Select(argument => TextOf(argument, match))];
                return parts.Contains(null) ? null : CreateText(
                    string.Concat(parts.Select(part => part!.Value.Text)),
                    parts.Select(part => part!.Value.Language).Distinct().Count() == 1 ? parts[0]!.Value.Language : string.Empty);
            case FunctionExpression { Function: QuestionFunction.FirstValue } choices:
                return choices.Arguments.Select(argument => ValueOf(argument, match)).FirstOrDefault(value => value is not null);
            case FunctionExpression { Function: QuestionFunction.Choose } choice:
                return IsTrue(choice.Arguments[0], match) switch
                {
                    true => ValueOf(choice.Arguments[1], match),
                    false => ValueOf(choice.Arguments[2], match),
                    null => null,
                };
            case FunctionExpression { Function: QuestionFunction.TextLength } text:
                return TextOf(text.Arguments[0], match) is (string measured, _) ? CreateWhole(new StringInfo(measured).LengthInTextElements) : null;
            case FunctionExpression { Function: QuestionFunction.Substring } text:
                return TakePart(text.Arguments, match);
            case FunctionExpression { Function: QuestionFunction.Absolute } number:
                return ValueOf(number.Arguments[0], match) is Literal signed && IsNumber(signed) ? signed with { Text = ReadNumber(signed) is < 0 and decimal below ? WriteNumber(-below) : WriteNumber(ReadNumber(signed)) } : null;
            case FunctionExpression { Function: QuestionFunction.Round } number:
                return ValueOf(number.Arguments[0], match) is Literal exact && IsNumber(exact) ? exact with { Text = WriteNumber(Math.Floor(ReadNumber(exact) + 0.5m)) } : null;
            case FunctionExpression { Function: QuestionFunction.Ceiling or QuestionFunction.Floor } number:
                return ValueOf(number.Arguments[0], match) is Literal fraction && IsNumber(fraction)
                    ? fraction with { Text = WriteNumber(number.Function == QuestionFunction.Ceiling ? Math.Ceiling(ReadNumber(fraction)) : Math.Floor(ReadNumber(fraction))) }
                    : null;
            case FunctionExpression { Function: QuestionFunction.ToInteger or QuestionFunction.ToDecimal or QuestionFunction.ToDouble } cast:
                return ValueOf(cast.Arguments[0], match) is Literal source ? Cast(source, cast.Function) : null;
            case FunctionExpression { Function: QuestionFunction.ToText } cast:
                return ValueOf(cast.Arguments[0], match) switch
                {
                    Iri iri => new Literal(iri.Value),
                    Literal { Datatype: Vocabulary.XsdString } same => same,
                    _ => null,
                };
            case FunctionExpression { Function: QuestionFunction.Replace } replace:
                return TextOf(replace.Arguments[0], match) is (string all, string allLanguage)
                    && TextOf(replace.Arguments[1], match) is ({ Length: > 0 } pattern, _)
                    && TextOf(replace.Arguments[2], match) is (string replacement, _)
                    ? CreateText(all.Replace(pattern, replacement, StringComparison.Ordinal), allLanguage)
                    : null;
            case FunctionExpression { Function: QuestionFunction.Year or QuestionFunction.Month or QuestionFunction.Day } part:
                return ValueOf(part.Arguments[0], match) is Literal { Datatype: Vocabulary.XsdDate } date
                    ? CreateWhole(int.Parse(date.Text.Split('-')[part.Function - QuestionFunction.Year], CultureInfo.InvariantCulture))
                    : null;
            default:
                throw new NotSupportedException();
        }
    }

    // Section 17.5. A text is converted when it is written as the datatype writes it, with or without space around it. A
    // text with a language and a date are no numbers.
    private static Literal? Cast(Literal value, QuestionFunction function)
    {
        bool isText = value.Datatype == Vocabulary.XsdString;
        string text = value.Text.Trim(' ', '\t', '\r', '\n');
        string form = function == QuestionFunction.ToInteger ? "^[+-]?[0-9]+$" : "^[+-]?([0-9]+(\\.[0-9]*)?|\\.[0-9]+)$";
        if (!IsNumber(value) && !(isText && System.Text.RegularExpressions.Regex.IsMatch(text, form)))
        {
            return null;
        }

        decimal number = decimal.Parse(text, CultureInfo.InvariantCulture);
        return function switch
        {
            QuestionFunction.ToInteger => new Literal(WriteNumber(Math.Truncate(number)), Vocabulary.XsdInteger),
            QuestionFunction.ToDecimal => new Literal(WriteNumber(number), Vocabulary.XsdDecimal),
            _ => new Literal(WriteNumber(number), Vocabulary.XsdDouble),
        };
    }

    // XPath's substring: the characters at each place p for which start <= p < start + length.
    private static Literal? TakePart(IReadOnlyList<Expression> arguments, Match match)
    {
        RdfTerm?[] places = [.. arguments.Skip(1).Select(argument => ValueOf(argument, match))];
        if (TextOf(arguments[0], match) is not (string text, string language) || places.Any(place => place is not Literal { Datatype: Vocabulary.XsdInteger }))
        {
            return null;
        }

        decimal start = ReadNumber((Literal)places[0]!);
        decimal end = places.Length > 1 ? start + ReadNumber((Literal)places[1]!) : decimal.MaxValue;
        string taken = string.Empty;
        for (int place = 1; place <= text.Length; place++)
        {
            taken += place >= start && place < end ? text[place - 1] : string.Empty;
        }

        return CreateText(taken, language);
    }

    private static Literal CreateWhole(int number) => new(number.ToString(CultureInfo.InvariantCulture), Vocabulary.XsdInteger);

    private static decimal ReadNumber(Literal number) => decimal.Parse(number.Text, CultureInfo.InvariantCulture);

    private static string WriteNumber(decimal number) => number.ToString("0.#####", CultureInfo.InvariantCulture);

    // Section 17.3 and XPath: whole numbers stay whole, except when they are divided.
    private static Literal? Calculate(Literal left, ArithmeticOperator operation, Literal right)
    {
        if (!IsNumber(left) || !IsNumber(right))
        {
            return null;
        }

        decimal first = decimal.Parse(left.Text, CultureInfo.InvariantCulture);
        decimal second = decimal.Parse(right.Text, CultureInfo.InvariantCulture);
        if (operation == ArithmeticOperator.Divide && second == 0)
        {
            return null;
        }

        decimal result = operation switch
        {
            ArithmeticOperator.Add => first + second,
            ArithmeticOperator.Subtract => first - second,
            ArithmeticOperator.Multiply => first * second,
            _ => first / second,
        };

        // The standard leaves it to each database how many digits of 1/3 it keeps.
        if (Math.Round(result, 5) != result)
        {
            throw new InexactAnswerException();
        }

        bool isWhole = operation != ArithmeticOperator.Divide && left.Datatype == Vocabulary.XsdInteger && right.Datatype == Vocabulary.XsdInteger;
        bool isReal = left.Datatype == Vocabulary.XsdDouble || right.Datatype == Vocabulary.XsdDouble;

        // A floating-point number keeps halves, quarters and so on exactly, and hardly any other fraction.
        if (isReal && result * 1024 % 1 != 0)
        {
            throw new InexactAnswerException();
        }

        string datatype = isReal ? Vocabulary.XsdDouble : isWhole ? Vocabulary.XsdInteger : Vocabulary.XsdDecimal;
        return new Literal(result.ToString("0.#####", CultureInfo.InvariantCulture), datatype);
    }

    private static bool IsNumber(RdfTerm term) => term is Literal { Datatype: Vocabulary.XsdInteger or Vocabulary.XsdDecimal or Vocabulary.XsdDouble };

    private static (string Text, string Language)? TextOf(Expression expression, Match match) =>
        ValueOf(expression, match) is Literal { Datatype: Vocabulary.XsdString or Vocabulary.RdfLangString } text ? (text.Text, text.Language ?? string.Empty) : null;

    private static Literal CreateText(string text, string language) =>
        language.Length == 0 ? new Literal(text) : new Literal(text, Vocabulary.RdfLangString, language);

    // Null when the two cannot be compared, which is an error.
    private static bool? Compare(RdfTerm left, ComparisonOperator comparison, RdfTerm right)
    {
        if (left is Literal first && right is Literal second && IsNumber(left) && IsNumber(right))
        {
            return Fits(decimal.Parse(first.Text, CultureInfo.InvariantCulture).CompareTo(decimal.Parse(second.Text, CultureInfo.InvariantCulture)), comparison);
        }

        if (left is Literal text && right is Literal otherText && text.Datatype == otherText.Datatype && text.Language == otherText.Language)
        {
            return Fits(string.CompareOrdinal(text.Text, otherText.Text), comparison);
        }

        // Two values of different kinds cannot be compared, not even to find that they differ.
        bool areBothValues = left is Literal && right is Literal;
        return areBothValues ? null : comparison switch
        {
            ComparisonOperator.Equal => left == right,
            ComparisonOperator.NotEqual => left != right,
            _ => null,
        };
    }

    private static bool Fits(int order, ComparisonOperator comparison) => comparison switch
    {
        ComparisonOperator.Equal => order == 0,
        ComparisonOperator.NotEqual => order != 0,
        ComparisonOperator.Less => order < 0,
        ComparisonOperator.LessOrEqual => order <= 0,
        ComparisonOperator.Greater => order > 0,
        _ => order >= 0,
    };
}

/// <summary>A statement with a path of properties, as the question writes it.</summary>
internal sealed record PathPattern(QuestionTerm Subject, StandardPath Path, QuestionTerm Object) : GroupElement
{
    /// <inheritdoc/>
    public override IEnumerable<string> Variables() => new[] { Subject, Object }.OfType<Variable>().Select(variable => variable.Name);
}

/// <summary>A path of SPARQL 1.1 section 9.</summary>
internal abstract record StandardPath;

/// <summary>One property.</summary>
internal sealed record StandardLink(string Property) : StandardPath;

/// <summary><c>^</c>.</summary>
internal sealed record StandardInverse(StandardPath Path) : StandardPath;

/// <summary><c>/</c>.</summary>
internal sealed record StandardSequence(StandardPath First, StandardPath Second) : StandardPath;

/// <summary><c>|</c>.</summary>
internal sealed record StandardAlternative(StandardPath Left, StandardPath Right) : StandardPath;

/// <summary>An answer has more digits than every database keeps, so there is nothing exact to compare with.</summary>
internal sealed class InexactAnswerException : Exception;
