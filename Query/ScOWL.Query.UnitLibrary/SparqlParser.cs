using ScOWL.Databases.Abstractions;
using ScOWL.Rdf;
using ScOWL.Rdf.Syntax;

namespace ScOWL.Query;

/// <summary>
/// Reads the part of SPARQL that ScOWL supports: SELECT with triple patterns, OPTIONAL, UNION, FILTER comparisons
/// joined by <c>&amp;&amp;</c>, FILTER NOT EXISTS, COUNT, SUM, AVG, MIN and MAX, GROUP BY, HAVING, DISTINCT, ORDER BY, LIMIT and OFFSET. It names anything else and refuses it.
/// </summary>
public sealed class SparqlParser
{
    private const string BaseIri = "";

    // Deeper nesting than anybody writes; without a limit, a hostile question could end the process.
    private const int DeepestNesting = 50;

    private static readonly string[] OtherForms = ["ASK", "CONSTRUCT", "DESCRIBE"];
    private static readonly string[] Updates = ["INSERT", "DELETE", "LOAD", "CLEAR", "CREATE", "DROP", "COPY", "MOVE", "ADD", "WITH"];
    private static readonly string[] OtherClauses = ["UNION", "MINUS", "GRAPH", "SERVICE", "BIND", "VALUES"];
    private static readonly string[] OtherModifiers = ["VALUES"];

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

    private readonly TermScanner _scanner;
    private readonly List<Calculation> _calculations = [];
    private int _nesting;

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

        bool isDistinct = _scanner.TryTakeKeyword("DISTINCT");
        List<string> named = ReadVariables();
        _scanner.TryTakeKeyword("WHERE");
        Group where = ReadGroup();

        List<string> groupBy = ReadGroupBy();
        List<GroupFilter> groupFilters = ReadHaving();
        IReadOnlyList<VariableOrder> order = ReadOrder();
        (long offset, long? limit) = ReadPaging();
        Refuse(OtherModifiers);
        if (!_scanner.IsAtEnd)
        {
            throw _scanner.Error("expected the question to end here.");
        }

        IReadOnlyList<string> answers = named.Count > 0 ? named : where.Variables();
        return new Question(answers, _calculations, groupBy, isDistinct, where, groupFilters, order, offset, limit);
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
        string? variable = isOverRows ? null : _scanner.ReadVariable();
        _scanner.Take(")");
        return new Calculation(string.Empty, function, variable, isDistinct);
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
            Calculation calculation = IsAtVariable() ? FindCalculation(_scanner.ReadVariable()) : ReadUnnamedCalculation();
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

    private Calculation FindCalculation(string name) =>
        _calculations.FirstOrDefault(calculation => calculation.Name == name)
        ?? throw _scanner.Error($"?{name} is not a calculation. Use FILTER for it, inside the braces.");

    private void RefuseOr()
    {
        if (_scanner.TryTake("||"))
        {
            throw _scanner.Error("ScOWL does not support || yet.");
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

        throw _scanner.Error("ScOWL supports only the calculations COUNT, SUM, AVG, MIN and MAX.");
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
        }

        _nesting--;
        return new Group(elements, filters);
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

    private void TakeEndOfPatterns()
    {
        bool isAtEnd = _scanner.TryTake(".")
            || _scanner.Next is '}' or '{'
            || _scanner.IsAtKeyword("FILTER")
            || _scanner.IsAtKeyword("OPTIONAL")
            || OtherClauses.Any(_scanner.IsAtKeyword);
        if (!isAtEnd)
        {
            throw _scanner.Error("expected '.' or '}'.");
        }
    }

    private void ReadPatterns(List<GroupElement> elements)
    {
        QuestionTerm subject = ReadTerm();
        if (subject is Known { Term: Literal })
        {
            throw _scanner.Error("a statement cannot be about a text or a number.");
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

            string predicate = _scanner.TryTakeTypeKeyword() ? Vocabulary.RdfType : _scanner.ReadIri().Value;
            do
            {
                elements.Add(new Pattern(subject, predicate, ReadTerm()));
            }
            while (_scanner.TryTake(","));
        }
        while (_scanner.TryTake(";"));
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

        if (_scanner.Next != '(')
        {
            throw _scanner.Error("ScOWL supports only NOT EXISTS, and comparisons in brackets, after FILTER, such as FILTER(?total > 100).");
        }

        _scanner.Take("(");
        do
        {
            QuestionTerm left = ReadTerm();
            ComparisonOperator comparison = ReadOperator();
            filters.Add(new Filter(left, comparison, ReadTerm()));
        }
        while (_scanner.TryTake("&&"));

        RefuseOr();
        _scanner.Take(")");
    }

    private ComparisonOperator ReadOperator()
    {
        foreach ((string symbol, ComparisonOperator comparison) in Operators)
        {
            if (_scanner.TryTake(symbol))
            {
                return comparison;
            }
        }

        throw _scanner.Error("expected one of = != < <= > >=.");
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
            bool isDescending = _scanner.TryTakeKeyword("DESC");
            if (isDescending || _scanner.TryTakeKeyword("ASC"))
            {
                _scanner.Take("(");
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
