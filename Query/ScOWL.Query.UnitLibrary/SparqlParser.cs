using System.Buffers;
using ScOWL.Databases.Abstractions;
using ScOWL.Rdf;
using ScOWL.Rdf.Syntax;

namespace ScOWL.Query;

/// <summary>
/// Reads the part of SPARQL that ScOWL supports: SELECT, also inside braces, with triple patterns, OPTIONAL, UNION, MINUS, BIND, VALUES, FILTER with
/// comparisons, IN, arithmetic, <c>&amp;&amp;</c>, <c>||</c>, <c>!</c>, paths with <c>/</c>, <c>^</c> and <c>|</c>, and functions for texts, numbers and dates, IF, COALESCE, FILTER EXISTS and NOT EXISTS, COUNT, SUM, AVG, MIN and MAX,
/// GROUP BY, HAVING, DISTINCT, ORDER BY, LIMIT and OFFSET. It names anything else and refuses it.
/// </summary>
public sealed class SparqlParser
{
    private const string BaseIri = "";

    // Deeper nesting than anybody writes; without a limit, a hostile question could end the process.
    private const int DeepestNesting = 50;

    // Each sign puts what stands before it one level deeper, and .NET ends the process when a stack is full. That happens
    // at about 1,500 levels on Windows.
    private const int MostSigns = 500;

    // A path is written once and followed for each value after it, so a short question could name millions of steps.
    private const int MostPathSteps = 500;

    private static readonly string[] OtherForms = ["ASK", "CONSTRUCT", "DESCRIBE"];
    private static readonly string[] Updates = ["INSERT", "DELETE", "LOAD", "CLEAR", "CREATE", "DROP", "COPY", "MOVE", "ADD", "WITH"];
    private static readonly string[] OtherClauses = ["UNION", "GRAPH", "SERVICE"];

    private static readonly (string Keyword, AggregateFunction Function)[] Functions =
    [
        ("COUNT", AggregateFunction.Count),
        ("SUM", AggregateFunction.Sum),
        ("AVG", AggregateFunction.Average),
        ("MIN", AggregateFunction.Minimum),
        ("MAX", AggregateFunction.Maximum),
    ];

    private static readonly (string Symbol, ComparisonOperator Operator)[] Operators =
    [
        ("<=", ComparisonOperator.LessOrEqual),
        (">=", ComparisonOperator.GreaterOrEqual),
        ("!=", ComparisonOperator.NotEqual),
        ("=", ComparisonOperator.Equal),
        ("<", ComparisonOperator.Less),
        (">", ComparisonOperator.Greater),
    ];

    // The numbers are the fewest and the most values that the function takes.
    private static readonly (string Keyword, QuestionFunction Function, int Fewest, int Most)[] ValueFunctions =
    [
        ("BOUND", QuestionFunction.HasValue, 1, 1),
        ("CONTAINS", QuestionFunction.Contains, 2, 2),
        ("STRSTARTS", QuestionFunction.StartsWith, 2, 2),
        ("STRENDS", QuestionFunction.EndsWith, 2, 2),
        ("LCASE", QuestionFunction.LowerCase, 1, 1),
        ("UCASE", QuestionFunction.UpperCase, 1, 1),
        ("STR", QuestionFunction.PlainText, 1, 1),
        ("LANG", QuestionFunction.Language, 1, 1),
        ("CONCAT", QuestionFunction.Concatenate, 0, int.MaxValue),
        ("COALESCE", QuestionFunction.FirstValue, 0, int.MaxValue),
        ("IF", QuestionFunction.Choose, 3, 3),
        ("STRLEN", QuestionFunction.TextLength, 1, 1),
        ("SUBSTR", QuestionFunction.Substring, 2, 3),
        ("ABS", QuestionFunction.Absolute, 1, 1),
        ("ROUND", QuestionFunction.Round, 1, 1),
        ("YEAR", QuestionFunction.Year, 1, 1),
        ("MONTH", QuestionFunction.Month, 1, 1),
        ("DAY", QuestionFunction.Day, 1, 1),
        ("CEIL", QuestionFunction.Ceiling, 1, 1),
        ("FLOOR", QuestionFunction.Floor, 1, 1),
    ];

    // A conversion is written as the IRI of its datatype, before brackets (SPARQL 1.1, section 17.5).
    private static readonly Dictionary<string, QuestionFunction> Casts = new(StringComparer.Ordinal)
    {
        [Vocabulary.XsdInteger] = QuestionFunction.ToInteger,
        [Vocabulary.XsdDecimal] = QuestionFunction.ToDecimal,
        [Vocabulary.XsdDouble] = QuestionFunction.ToDouble,
        [Vocabulary.XsdString] = QuestionFunction.ToText,
    };

    private static readonly string[] OtherFunctions =
    [
        "SAMETERM", "ISIRI", "ISURI", "ISBLANK", "ISLITERAL", "ISNUMERIC", "DATATYPE", "LANGMATCHES",
        "STRBEFORE", "STRAFTER", "ENCODE_FOR_URI", "STRLANG", "STRDT", "IRI", "URI", "BNODE", "UUID", "STRUUID",
        "RAND", "NOW", "HOURS", "MINUTES", "SECONDS", "TIMEZONE", "TZ",
        "MD5", "SHA1", "SHA256", "SHA384", "SHA512", "COUNT", "SUM", "AVG", "MIN", "MAX", "SAMPLE", "GROUP_CONCAT",
    ];

    private static readonly SearchValues<char> RegularExpressionSigns = SearchValues.Create(@"\.+*?()[]{}|^$");

    private readonly TermScanner _scanner;
    // Those of the SELECT that is being read.
    private List<Calculation> _calculations = [];

    // What SELECT and HAVING work out for each match, which is the same as a BIND at the end of the question's braces.
    private List<Assignment> _assignments = [];
    private int _nesting;
    private int _signs;
    private int _pathSteps;
    private int _pathVariables;
    private int _parts;

    // A '?' after a property in a path starts a variable or stands for "zero or one". Only reading on tells which.
    private string? _variableAfterPath;

    private SparqlParser(string text) =>
        _scanner = new TermScanner(text, BaseIri, (line, column, problem) => new QuestionException($"The question, line {line}, column {column}: {problem}"));

    /// <summary>Reads a question.</summary>
    /// <param name="text">The SPARQL.</param>
    /// <returns>The question.</returns>
    /// <exception cref="QuestionException">It is not SPARQL, or not a part that ScOWL supports.</exception>
    public static Question Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new SparqlParser(text).ReadQuestion();
    }

    private Question ReadQuestion()
    {
        ReadPrologue();
        if (Updates.Any(_scanner.TryTakeKeyword))
        {
            throw _scanner.Error("ScOWL only reads. It cannot change data.");
        }

        Refuse(OtherForms);
        if (!_scanner.TryTakeKeyword("SELECT"))
        {
            throw _scanner.Error("expected SELECT.");
        }

        return ReadSelect(isInner: false);
    }

    // What follows the word SELECT: the whole question, or a question inside braces, which ends before the closing one.
    private Question ReadSelect(bool isInner)
    {
        bool isDistinct = _scanner.TryTakeKeyword("DISTINCT");
        List<string> named = ReadVariables();
        _scanner.TryTakeKeyword("WHERE");
        Group where = ReadGroup();

        List<string> groupBy = ReadGroupBy();
        List<GroupFilter> groupFilters = ReadHaving();
        if (isInner)
        {
            RefuseInInnerSelect("ORDER", "LIMIT", "OFFSET", "VALUES");
        }

        IReadOnlyList<VariableOrder> order = ReadOrder();
        (long offset, long? limit) = ReadPaging();
        if (_scanner.TryTakeKeyword("VALUES"))
        {
            // These join the matches after the filters in the braces, so the braces become a group of their own.
            where = _calculations.Count == 0 && groupBy.Count == 0
                ? new Group([new Alternatives([where]), ReadValues()], [])
                : throw _scanner.Error("ScOWL does not support VALUES after the last brace together with a calculation or GROUP BY. Move it inside the braces.");
        }

        if (!isInner && !_scanner.IsAtEnd)
        {
            throw _scanner.Error("expected the question to end here.");
        }

        // SELECT works out its values after the filters. Here they are worked out before, which a FILTER must not notice.
        string? early = GroupScope.MentionedIn(new Group([], where.Filters))
            .FirstOrDefault(name => _assignments.Any(assignment => assignment.Variable == name));
        if (early is not null)
        {
            throw _scanner.Error($"SELECT cannot give ?{early} a value, because a FILTER in the question already uses that name. Choose another name after AS.");
        }

        where = where with { Elements = [.. where.Elements, .. _assignments] };
        IReadOnlyList<string> answers = named.Count > 0 ? named : [.. where.Variables().Where(OwnNames.IsWritten)];
        return new Question(answers, _calculations, groupBy, isDistinct, where, groupFilters, order, offset, limit);
    }

    private void RefuseInInnerSelect(params string[] keywords)
    {
        string? found = keywords.FirstOrDefault(_scanner.IsAtKeyword);
        if (found is not null)
        {
            throw _scanner.Error($"ScOWL does not support {(found == "ORDER" ? "ORDER BY" : found)} in an inner SELECT yet.");
        }
    }

    // The braces have been opened. The inner SELECT has results and calculations of its own.
    private SubSelect ReadInnerSelect()
    {
        (List<Calculation> calculations, List<Assignment> assignments) = (_calculations, _assignments);
        (_calculations, _assignments) = ([], []);
        Question question = ReadSelect(isInner: true);
        (_calculations, _assignments) = (calculations, assignments);
        _scanner.Take("}");
        return new SubSelect(question);
    }

    private void ReadPrologue()
    {
        while (true)
        {
            if (_scanner.TryTakeKeyword("PREFIX"))
            {
                _scanner.ReadPrefixDeclaration();
            }
            else if (_scanner.TryTakeKeyword("BASE"))
            {
                _scanner.ReadBaseDeclaration();
            }
            else
            {
                return;
            }
        }
    }

    // An empty list stands for *, which means every variable in the patterns.
    private List<string> ReadVariables()
    {
        List<string> variables = [];
        if (_scanner.TryTake("*"))
        {
            return variables;
        }

        while (IsAtVariable() || _scanner.Next == '(')
        {
            variables.Add(IsAtVariable() ? _scanner.ReadVariable() : ReadCalculation());
        }

        return variables.Count > 0 ? variables : throw _scanner.Error("expected * or a variable such as '?name'.");
    }

    private string ReadCalculation()
    {
        _scanner.Take("(");
        if (!Functions.Any(function => _scanner.IsAtKeyword(function.Keyword)))
        {
            Assignment assignment = ReadRestOfAssignment();
            _assignments.Add(assignment);
            ThrowIfTooManyParts(++_parts);
            return assignment.Variable;
        }

        Calculation unnamed = ReadUnnamedCalculation();
        if (!_scanner.TryTakeKeyword("AS"))
        {
            throw _scanner.Error("expected AS and a name for the result, such as (COUNT(*) AS ?count).");
        }

        string name = _scanner.ReadVariable();
        _scanner.Take(")");
        _calculations.Add(unnamed with { Name = name });
        return name;
    }

    private Calculation ReadUnnamedCalculation()
    {
        AggregateFunction function = ReadFunction();
        _scanner.Take("(");
        bool isDistinct = _scanner.TryTakeKeyword("DISTINCT");
        bool isOverRows = function == AggregateFunction.Count && !isDistinct && _scanner.TryTake("*");
        string? variable = isOverRows ? null : ReadWhatToCalculateOver();
        _scanner.Take(")");
        return new Calculation(string.Empty, function, variable, isDistinct);
    }

    private string ReadWhatToCalculateOver()
    {
        if (_scanner.Next == '*')
        {
            return _scanner.ReadVariable();
        }

        Expression value = ReadExpression();
        if (value is TermExpression { Term: Variable variable })
        {
            return variable.Name;
        }

        string name = OwnNames.OfValue(_assignments.Count + 1);
        _assignments.Add(new Assignment(name, value));
        ThrowIfTooManyParts(++_parts);
        return name;
    }

    private List<GroupFilter> ReadHaving()
    {
        List<GroupFilter> filters = [];
        if (!_scanner.TryTakeKeyword("HAVING"))
        {
            return filters;
        }

        _scanner.Take("(");
        do
        {
            RefuseExists("HAVING");
            if (IsAtVariable())
            {
                RefuseVariableInHaving(_scanner.ReadVariable());
            }

            Calculation calculation = ReadUnnamedCalculation();
            ComparisonOperator comparison = ReadOperator();
            if (!_scanner.IsAtLiteral)
            {
                throw _scanner.Error("ScOWL supports only a value here, such as HAVING(COUNT(*) > 5).");
            }

            filters.Add(new GroupFilter(calculation, comparison, _scanner.ReadLiteral()));
        }
        while (_scanner.TryTake("&&"));

        RefuseOr();
        _scanner.Take(")");
        return filters;
    }

    // SPARQL 1.1 applies HAVING before SELECT names its results, so another engine would not know the name.
    private void RefuseVariableInHaving(string name) =>
        throw _scanner.Error(_calculations.Any(calculation => calculation.Name == name)
            ? $"HAVING cannot use ?{name}, because SPARQL applies HAVING before SELECT names ?{name}. Write the calculation again, such as HAVING(COUNT(*) > 5)."
            : $"?{name} is not a calculation. Use FILTER for it, inside the braces.");

    private void RefuseOr()
    {
        if (_scanner.TryTake("||"))
        {
            throw _scanner.Error("ScOWL does not support || in HAVING yet.");
        }
    }

    private void RefuseExists(string place)
    {
        bool isNegated = _scanner.TryTakeKeyword("NOT");
        if (_scanner.TryTakeKeyword("EXISTS"))
        {
            throw _scanner.Error($"ScOWL does not support EXISTS in {place}.");
        }

        if (isNegated)
        {
            throw _scanner.Error($"expected EXISTS after NOT, which ScOWL does not support in {place}.");
        }
    }

    private AggregateFunction ReadFunction()
    {
        foreach ((string keyword, AggregateFunction function) in Functions)
        {
            if (_scanner.TryTakeKeyword(keyword))
            {
                return function;
            }
        }

        throw _scanner.Error("ScOWL supports only the calculations COUNT, SUM, AVG, MIN and MAX here.");
    }

    private List<string> ReadGroupBy()
    {
        List<string> variables = [];
        if (!_scanner.TryTakeKeyword("GROUP"))
        {
            return variables;
        }

        if (!_scanner.TryTakeKeyword("BY"))
        {
            throw _scanner.Error("expected BY after GROUP.");
        }

        while (IsAtVariable())
        {
            variables.Add(_scanner.ReadVariable());
        }

        return variables.Count > 0 ? variables : throw _scanner.Error("expected a variable to group by.");
    }

    private Group ReadGroup()
    {
        if (++_nesting > DeepestNesting)
        {
            throw _scanner.Error($"braces are nested more than {DeepestNesting} deep.");
        }

        List<GroupElement> elements = [];
        List<MatchCondition> filters = [];
        _scanner.Take("{");
        if (_scanner.TryTakeKeyword("SELECT"))
        {
            SubSelect inner = ReadInnerSelect();
            _nesting--;
            return new Group([inner], []);
        }

        while (!_scanner.TryTake("}"))
        {
            Refuse(OtherClauses);
            if (_scanner.TryTakeKeyword("FILTER"))
            {
                ReadFilter(filters);
                _scanner.TryTake(".");
            }
            else if (_scanner.TryTakeKeyword("OPTIONAL"))
            {
                elements.Add(new Optional(ReadGroup()));
                _scanner.TryTake(".");
            }
            else if (_scanner.TryTakeKeyword("MINUS"))
            {
                elements.Add(new Minus(ReadGroup()));
                _scanner.TryTake(".");
            }
            else if (_scanner.TryTakeKeyword("BIND"))
            {
                elements.Add(ReadAssignment());
                _scanner.TryTake(".");
            }
            else if (_scanner.TryTakeKeyword("VALUES"))
            {
                elements.Add(ReadValues());
                _scanner.TryTake(".");
            }
            else if (_scanner.Next == '{')
            {
                elements.Add(ReadAlternatives());
                _scanner.TryTake(".");
            }
            else
            {
                ReadPatterns(elements);
                TakeEndOfPatterns();
            }

            ThrowIfTooManyParts(_parts + elements.Count + filters.Count);
        }

        _parts += elements.Count + filters.Count;

        _nesting--;
        return new Group(elements, filters);
    }

    // Planning takes the square of this, so a question with tens of thousands of parts would take hours.
    private void ThrowIfTooManyParts(int parts)
    {
        const int MostParts = 2_000;
        if (parts > MostParts)
        {
            throw _scanner.Error($"the question has more than {MostParts} statements, FILTERs, BINDs and other parts. Ask smaller questions.");
        }
    }

    private Alternatives ReadAlternatives()
    {
        List<Group> branches = [];
        do
        {
            branches.Add(ReadGroup());
        }
        while (_scanner.TryTakeKeyword("UNION"));

        return new Alternatives(branches);
    }

    // With one variable, the brackets around it and around each of its values may be left out.
    private ValueList ReadValues()
    {
        bool hasBrackets = _scanner.TryTake("(");
        List<string> names = [];
        do
        {
            string name = _scanner.ReadVariable();
            if (names.Contains(name))
            {
                throw _scanner.Error($"VALUES names ?{name} twice.");
            }

            names.Add(name);
        }
        while (hasBrackets && !_scanner.TryTake(")"));

        List<IReadOnlyList<RdfTerm?>> rows = [];
        _scanner.Take("{");
        while (!_scanner.TryTake("}"))
        {
            rows.Add(hasBrackets ? ReadRow(names.Count) : [ReadListedValue()]);
        }

        return new ValueList(names, rows);
    }

    private List<RdfTerm?> ReadRow(int count)
    {
        List<RdfTerm?> row = [];
        _scanner.Take("(");
        while (!_scanner.TryTake(")"))
        {
            row.Add(ReadListedValue());
        }

        return row.Count == count ? row : throw _scanner.Error($"VALUES needs {count} in each pair of brackets, not {row.Count}.");
    }

    private RdfTerm? ReadListedValue()
    {
        if (_scanner.TryTakeKeyword("UNDEF"))
        {
            return null;
        }

        return ReadTerm() is Known known ? known.Term : throw _scanner.Error("VALUES can list only fixed values and UNDEF, not variables.");
    }

    private void TakeEndOfPatterns()
    {
        bool isAtEnd = _scanner.TryTake(".")
            || _scanner.Next is '}' or '{'
            || _scanner.IsAtKeyword("FILTER")
            || _scanner.IsAtKeyword("OPTIONAL")
            || _scanner.IsAtKeyword("MINUS")
            || _scanner.IsAtKeyword("BIND")
            || _scanner.IsAtKeyword("VALUES")
            || OtherClauses.Any(_scanner.IsAtKeyword);
        if (!isAtEnd)
        {
            throw _scanner.Error("expected '.' or '}'.");
        }
    }

    private void ReadPatterns(List<GroupElement> elements)
    {
        QuestionTerm subject = ReadTerm();
        bool isText = subject is Known { Term: Literal };
        if (isText && _scanner.Next is ';' or '.' or '}')
        {
            throw TextAsSubject();
        }

        do
        {
            if (_scanner.Next is ';' or '.' or '}')
            {
                continue;
            }

            if (IsAtVariable())
            {
                throw _scanner.Error("ScOWL does not support a variable as the property yet.");
            }

            PropertyPath path = ReadPath();
            if (isText && !StartsBackwards(path, isTurned: false))
            {
                throw TextAsSubject();
            }

            do
            {
                // A plain property is one statement, which the question may make as often as it likes.
                _pathSteps += path is PathLink ? 0 : path.Length;
                if (_pathSteps > MostPathSteps)
                {
                    throw _scanner.Error($"the paths of the question have more than {MostPathSteps} steps.");
                }

                Follow(elements, subject, path, ReadObject());
            }
            while (_scanner.TryTake(","));
        }
        while (_scanner.TryTake(";"));
    }

    private Exception TextAsSubject() => _scanner.Error("a statement cannot be about a text or a number.");

    // Whether every way along the path begins with a property that is turned round, so that what the path starts
    // at is the value of a statement and not what it is about.
    private static bool StartsBackwards(PropertyPath path, bool isTurned) => path switch
    {
        PathBackwards backwards => StartsBackwards(backwards.Path, !isTurned),
        PathSequence sequence => StartsBackwards(sequence.Steps[isTurned ? sequence.Steps.Count - 1 : 0], isTurned),
        PathChoice choice => choice.Paths.All(side => StartsBackwards(side, isTurned)),
        _ => isTurned,
    };

    private QuestionTerm ReadObject()
    {
        string? read = _variableAfterPath;
        _variableAfterPath = null;
        return read is null ? ReadTerm() : new Variable(read);
    }

    // Reads a path of SPARQL 1.1 section 9.1, from its loosest parts, joined by |, to its tightest.
    private PropertyPath ReadPath()
    {
        List<PropertyPath> choices = [ReadPathSequence()];
        while (_variableAfterPath is null && _scanner.TryTake("|"))
        {
            choices.Add(ReadPathSequence());
        }

        return choices is [PropertyPath only] ? only : new PathChoice(choices);
    }

    private PropertyPath ReadPathSequence()
    {
        List<PropertyPath> steps = [ReadPathStep()];
        while (_variableAfterPath is null && _scanner.TryTake("/"))
        {
            steps.Add(ReadPathStep());
        }

        return steps is [PropertyPath only] ? only : new PathSequence(steps);
    }

    private PropertyPath ReadPathStep()
    {
        bool isBackwards = _scanner.TryTake("^");
        PropertyPath step;
        if (_scanner.TryTake("("))
        {
            // Only a bracket nests. A plain property counts as no level.
            if (++_nesting > DeepestNesting)
            {
                throw _scanner.Error($"brackets are nested more than {DeepestNesting} deep.");
            }

            step = ReadPath();
            _nesting--;
            if (_variableAfterPath is not null)
            {
                throw _scanner.Error($"expected ')' before ?{_variableAfterPath}.");
            }

            _scanner.Take(")");
        }
        else if (_scanner.Next == '!')
        {
            throw UnsupportedPath('!');
        }
        else
        {
            step = new PathLink(_scanner.TryTakeTypeKeyword() ? Vocabulary.RdfType : _scanner.ReadIri().Value);
        }

        RefuseRepetition();
        return isBackwards ? new PathBackwards(step) : step;
    }

    private void RefuseRepetition()
    {
        // A '+' before a digit is the sign of a number.
        if (_scanner.Next == '*' || (_scanner.Next == '+' && !_scanner.IsAtLiteral))
        {
            throw UnsupportedPath(_scanner.Next);
        }

        if (_scanner.Next == '?')
        {
            try
            {
                _variableAfterPath = _scanner.ReadVariable();
            }
            catch (QuestionException)
            {
                throw UnsupportedPath('?');
            }
        }
    }

    private Exception UnsupportedPath(char sign) =>
        _scanner.Error($"ScOWL does not support a path with {sign} yet. It supports paths with /, ^ and |.");

    // Rewrites a path into statements and UNION, as SPARQL 1.1 sections 18.2.2.4 and 18.4 define it. A match counts once
    // for each way along the path, so the things passed on the way stay variables, and each side of a | a side of a UNION.
    private void Follow(List<GroupElement> elements, QuestionTerm subject, PropertyPath path, QuestionTerm value)
    {
        switch (path)
        {
            case PathLink link:
                elements.Add(new Pattern(subject, link.Property, value));
                break;
            case PathBackwards backwards:
                Follow(elements, value, backwards.Path, subject);
                break;
            case PathSequence sequence:
                QuestionTerm from = subject;
                for (int place = 0; place < sequence.Steps.Count; place++)
                {
                    QuestionTerm to = place == sequence.Steps.Count - 1 ? value : new Variable(OwnNames.OfPath(++_pathVariables));
                    Follow(elements, from, sequence.Steps[place], to);
                    from = to;
                }

                break;
            case PathChoice choice:
                elements.Add(new Alternatives([.. choice.Paths.Select(side => GroupAlong(subject, side, value))]));
                break;
            default:
                throw new NotSupportedException($"Unknown path {path.GetType().Name}.");
        }
    }

    private Group GroupAlong(QuestionTerm subject, PropertyPath path, QuestionTerm value)
    {
        List<GroupElement> elements = [];
        Follow(elements, subject, path, value);
        return new Group(elements, []);
    }

    private void ReadFilter(List<MatchCondition> filters)
    {
        if (_scanner.TryTakeKeyword("NOT"))
        {
            if (!_scanner.TryTakeKeyword("EXISTS"))
            {
                throw _scanner.Error("expected EXISTS after NOT.");
            }

            filters.Add(new NotExists(ReadGroup()));
            return;
        }

        if (TryReadFunction() is Expression function)
        {
            filters.Add(new Filter(function));
            return;
        }

        // A conversion needs no brackets around it.
        if (_scanner.Next != '(' && !IsAtVariable() && !_scanner.IsAtLiteral)
        {
            filters.Add(new Filter(ReadCast(_scanner.ReadIri())));
            return;
        }

        _scanner.Take("(");
        Expression expression = ReadExpression();
        _scanner.Take(")");

        // Parts joined by && are filters of their own, which the planner can use one by one.
        IReadOnlyList<Expression> parts = expression is AndExpression and ? and.Parts : [expression];
        filters.AddRange(parts.Select(part => new Filter(part)));
    }

    private Assignment ReadAssignment()
    {
        _scanner.Take("(");
        return ReadRestOfAssignment();
    }

    private Assignment ReadRestOfAssignment()
    {
        Expression value = ReadExpression();
        if (!_scanner.TryTakeKeyword("AS"))
        {
            throw _scanner.Error("expected AS and a name for the result, such as (LCASE(?name) AS ?small).");
        }

        string name = _scanner.ReadVariable();
        _scanner.Take(")");
        return new Assignment(name, value);
    }

    // Reads an expression from its loosest parts, joined by ||, to its tightest.
    private Expression ReadExpression()
    {
        if (++_nesting > DeepestNesting)
        {
            throw _scanner.Error($"brackets are nested more than {DeepestNesting} deep.");
        }

        List<Expression> parts = [ReadAnd()];
        while (_scanner.TryTake("||"))
        {
            parts.Add(ReadAnd());
        }

        _nesting--;
        return parts is [Expression only] ? only : new OrExpression(parts);
    }

    private Expression ReadAnd()
    {
        List<Expression> parts = [ReadComparison()];
        while (_scanner.TryTake("&&"))
        {
            parts.Add(ReadComparison());
        }

        return parts is [Expression only] ? only : new AndExpression(parts);
    }

    private Expression ReadComparison()
    {
        Expression left = ReadSum();
        if (_scanner.TryTakeKeyword("IN"))
        {
            return ReadList(left);
        }

        if (_scanner.TryTakeKeyword("NOT"))
        {
            return _scanner.TryTakeKeyword("IN") ? new NotExpression(ReadList(left)) : throw _scanner.Error("expected IN after NOT.");
        }

        return FindOperator() is ComparisonOperator comparison
            ? new ComparisonExpression(left, comparison, ReadSum())
            : left;
    }

    private Expression ReadSum()
    {
        Expression left = ReadProduct();
        while (_scanner.Next is '+' or '-')
        {
            ArithmeticOperator operation = _scanner.Next == '+' ? ArithmeticOperator.Add : ArithmeticOperator.Subtract;
            _scanner.Take(_scanner.Next.ToString());
            left = Calculate(left, operation, ReadProduct());
        }

        return left;
    }

    private Expression ReadProduct()
    {
        Expression left = ReadPart();
        while (_scanner.Next is '*' or '/')
        {
            ArithmeticOperator operation = _scanner.Next == '*' ? ArithmeticOperator.Multiply : ArithmeticOperator.Divide;
            _scanner.Take(_scanner.Next.ToString());
            left = Calculate(left, operation, ReadPart());
        }

        return left;
    }

    private ArithmeticExpression Calculate(Expression left, ArithmeticOperator operation, Expression right) => ++_signs <= MostSigns
        ? new ArithmeticExpression(left, operation, right)
        : throw _scanner.Error($"a question can calculate with +, -, * and / at most {MostSigns} times.");

    // Being in a list means being equal to one of its values.
    private OrExpression ReadList(Expression left) =>
        new([.. ReadArguments().Select(value => new ComparisonExpression(left, ComparisonOperator.Equal, value))]);

    private Expression ReadPart()
    {
        bool isOpposite = false;
        while (_scanner.TryTake("!"))
        {
            isOpposite = !isOpposite;
        }

        Expression part = ReadPlainPart();
        return isOpposite ? new NotExpression(part) : part;
    }

    private Expression ReadPlainPart()
    {
        if (_scanner.TryTake("("))
        {
            Expression inner = ReadExpression();
            _scanner.Take(")");
            return inner;
        }

        bool isNumberWithoutSign = !_scanner.IsAtLiteral && _scanner.TryTake("+");
        bool isNegative = !isNumberWithoutSign && !_scanner.IsAtLiteral && _scanner.TryTake("-");
        if (isNumberWithoutSign || isNegative)
        {
            TermExpression zero = new(new Known(new Literal("0", Vocabulary.XsdInteger)));
            return Calculate(zero, isNegative ? ArithmeticOperator.Subtract : ArithmeticOperator.Add, ReadNested());
        }

        if (TryReadFunction() is Expression function)
        {
            return function;
        }

        QuestionTerm term = ReadTerm();
        return term is Known { Term: Iri iri } && _scanner.Next == '(' ? ReadCast(iri) : new TermExpression(term);
    }

    private FunctionExpression ReadCast(Iri name)
    {
        if (!Casts.TryGetValue(name.Value, out QuestionFunction function))
        {
            throw _scanner.Error($"ScOWL does not support the function <{name.Value}> yet.");
        }

        List<Expression> arguments = ReadArguments();
        return arguments.Count == 1
            ? new FunctionExpression(function, arguments)
            : throw _scanner.Error($"{Conversions.NameOf(function)} needs 1 in its brackets, not {arguments.Count}.");
    }

    private Expression ReadNested()
    {
        if (++_nesting > DeepestNesting)
        {
            throw _scanner.Error($"signs are nested more than {DeepestNesting} deep.");
        }

        Expression part = ReadPlainPart();
        _nesting--;
        return part;
    }

    private Expression? TryReadFunction()
    {
        if (_scanner.TryTakeKeyword("EXISTS"))
        {
            return new ExistsExpression(ReadGroup());
        }

        if (_scanner.TryTakeKeyword("NOT"))
        {
            return _scanner.TryTakeKeyword("EXISTS") ? new NotExpression(new ExistsExpression(ReadGroup())) : throw _scanner.Error("expected EXISTS after NOT.");
        }

        Refuse(OtherFunctions);
        if (_scanner.TryTakeKeyword("REGEX"))
        {
            return ReadRegularExpression();
        }

        if (_scanner.TryTakeKeyword("REPLACE"))
        {
            return ReadReplacement();
        }

        foreach ((string keyword, QuestionFunction function, int fewest, int most) in ValueFunctions)
        {
            if (!_scanner.TryTakeKeyword(keyword))
            {
                continue;
            }

            List<Expression> arguments = ReadArguments();
            if (arguments.Count < fewest || arguments.Count > most)
            {
                string needed = fewest == most ? $"{fewest}" : $"{fewest} or {most}";
                throw _scanner.Error($"{keyword} needs {needed} in its brackets, not {arguments.Count}.");
            }

            return function == QuestionFunction.HasValue && arguments[0] is not TermExpression { Term: Variable }
                ? throw _scanner.Error("BOUND needs a variable, such as BOUND(?name).")
                : new FunctionExpression(function, arguments);
        }

        return null;
    }

    private List<Expression> ReadArguments()
    {
        List<Expression> arguments = [];
        _scanner.Take("(");
        if (_scanner.TryTake(")"))
        {
            return arguments;
        }

        do
        {
            arguments.Add(ReadExpression());
        }
        while (_scanner.TryTake(","));

        _scanner.Take(")");
        return arguments;
    }

    // Few databases know regular expressions, and each knows its own kind. Most questions only look for a plain text.
    private FunctionExpression ReadRegularExpression()
    {
        List<Expression> arguments = ReadArguments();
        string? options = arguments.Count == 3 ? TextOf(arguments[2]) : string.Empty;
        if (arguments.Count is not (2 or 3) || TextOf(arguments[1]) is not string pattern || options is not ("" or "i"))
        {
            throw _scanner.Error("ScOWL supports REGEX only as REGEX(?name, \"text\") or REGEX(?name, \"text\", \"i\").");
        }

        bool isAtStart = pattern.StartsWith('^');
        bool isAtEnd = pattern.EndsWith('$');
        string text = pattern[(isAtStart ? 1 : 0)..(isAtEnd ? ^1 : ^0)];
        if ((isAtStart && isAtEnd) || text.AsSpan().ContainsAny(RegularExpressionSigns))
        {
            throw _scanner.Error("ScOWL supports REGEX only for a plain text, with ^ before it or $ after it. Use CONTAINS, STRSTARTS, STRENDS or = instead.");
        }

        QuestionFunction function = isAtStart ? QuestionFunction.StartsWith
            : isAtEnd ? QuestionFunction.EndsWith
            : QuestionFunction.Contains;
        Expression[] both = [arguments[0], new TermExpression(new Known(new Literal(text)))];
        return new FunctionExpression(function, options == "i" ? [.. both.Select(InSmallLetters)] : both);
    }

    // The pattern of REPLACE is a regular expression, so the same is asked of it as of the one of REGEX.
    private FunctionExpression ReadReplacement()
    {
        List<Expression> arguments = ReadArguments();
        bool isPlain = arguments.Count is 3 or 4
            && TextOf(arguments[1]) is string pattern
            && !pattern.AsSpan().ContainsAny(RegularExpressionSigns)
            && TextOf(arguments[2]) is string replacement
            && !replacement.AsSpan().ContainsAny('$', '\\')
            && (arguments.Count == 3 || TextOf(arguments[3]) is "");
        return isPlain
            ? new FunctionExpression(QuestionFunction.Replace, [.. arguments.Take(3)])
            : throw _scanner.Error("ScOWL supports REPLACE only as REPLACE(?name, \"text\", \"other text\"), with plain texts: no signs of regular expressions in the first, no $ or \\ in the second, and no flags.");
    }

    private static FunctionExpression InSmallLetters(Expression text) => new(QuestionFunction.LowerCase, [text]);

    private static string? TextOf(Expression expression) =>
        expression is TermExpression { Term: Known { Term: Literal { Datatype: Vocabulary.XsdString } literal } } ? literal.Text : null;

    private ComparisonOperator ReadOperator() => FindOperator() ?? throw _scanner.Error("expected one of = != < <= > >=.");

    private ComparisonOperator? FindOperator()
    {
        foreach ((string symbol, ComparisonOperator comparison) in Operators)
        {
            if (_scanner.TryTake(symbol))
            {
                return comparison;
            }
        }

        return null;
    }

    private List<VariableOrder> ReadOrder()
    {
        List<VariableOrder> order = [];
        if (!_scanner.TryTakeKeyword("ORDER"))
        {
            return order;
        }

        if (!_scanner.TryTakeKeyword("BY"))
        {
            throw _scanner.Error("expected BY after ORDER.");
        }

        while (true)
        {
            RefuseExists("ORDER BY");
            bool isDescending = _scanner.TryTakeKeyword("DESC");
            if (isDescending || _scanner.TryTakeKeyword("ASC"))
            {
                _scanner.Take("(");
                RefuseExists("ORDER BY");
                order.Add(new VariableOrder(_scanner.ReadVariable(), isDescending));
                _scanner.Take(")");
            }
            else if (IsAtVariable())
            {
                order.Add(new VariableOrder(_scanner.ReadVariable(), IsDescending: false));
            }
            else
            {
                return order.Count > 0 ? order : throw _scanner.Error("expected a variable to sort by.");
            }
        }
    }

    private (long Offset, long? Limit) ReadPaging()
    {
        long offset = 0;
        long? limit = null;
        while (true)
        {
            if (_scanner.TryTakeKeyword("LIMIT"))
            {
                limit = _scanner.ReadCount();
            }
            else if (_scanner.TryTakeKeyword("OFFSET"))
            {
                offset = _scanner.ReadCount();
            }
            else
            {
                return (offset, limit);
            }
        }
    }

    private QuestionTerm ReadTerm()
    {
        if (IsAtVariable())
        {
            return new Variable(_scanner.ReadVariable());
        }

        if (_scanner.Next is '[' or '(' or '_')
        {
            throw _scanner.Error("ScOWL does not support blank nodes, lists or calculations in a question yet.");
        }

        return new Known(_scanner.IsAtLiteral ? _scanner.ReadLiteral() : _scanner.ReadIri());
    }

    private bool IsAtVariable() => _scanner.Next is '?' or '$';

    private void Refuse(string[] keywords)
    {
        string? found = keywords.FirstOrDefault(_scanner.TryTakeKeyword);
        if (found is not null)
        {
            throw _scanner.Error($"ScOWL does not support {found} yet.");
        }
    }
}
