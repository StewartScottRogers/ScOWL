using ScOWL.Databases.Abstractions;
using ScOWL.Mapping;
using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>What a variable is in one block: a shape, and the values that fill it. A fixed term needs no values.</summary>
internal sealed record BoundTerm(TermShape Shape, IReadOnlyList<Operand> Values)
{
    /// <summary>
    /// Gets the datatype of a number or a date whose column has none in the mapping, from what the ontology says about the
    /// property. It serves only to calculate: an answer keeps the type that the database gives.
    /// </summary>
    internal string? KnownDatatype { get; init; }

    internal static BoundTerm Of(RdfTerm term) => new(new FixedShape(term), []);
}

/// <summary>
/// One way to make every pattern true, while the planner builds it. Adding to a block makes a new one,
/// and gives null when the result could never hold a row.
/// </summary>
internal sealed class PlanBlock
{
    // Every block of one question adds to the same set, so that it also keeps what the blocks of EXISTS and MINUS use.
    private readonly HashSet<(TableName Table, string Column, bool AsText)> _columnUses;

    private readonly List<TableUse> _tables;
    private readonly List<Condition> _conditions;
    private readonly Dictionary<string, BoundTerm> _variables;

    private PlanBlock(IEnumerable<TableUse> tables, IEnumerable<Condition> conditions, IReadOnlyDictionary<string, BoundTerm> variables, string branch, HashSet<(TableName Table, string Column, bool AsText)> columnUses)
    {
        Branch = branch;
        _columnUses = columnUses;
        _tables = [.. tables];
        _conditions = [.. conditions];
        _variables = new Dictionary<string, BoundTerm>(variables);
    }

    internal IReadOnlyList<TableUse> Tables => _tables;

    internal IReadOnlyList<Condition> Conditions => _conditions;

    /// <summary>Gets which side of each UNION this block took. SPARQL gives an answer again for each side it is found on.</summary>
    internal string Branch { get; }

    /// <summary>Starts the blocks of a question.</summary>
    internal static PlanBlock Start() => Start([]);

    /// <summary>Starts the blocks of an inner question, which shares the columns that are used with the one around it.</summary>
    internal static PlanBlock Start(HashSet<(TableName Table, string Column, bool AsText)> columnUses) =>
        new([], [], new Dictionary<string, BoundTerm>(), string.Empty, columnUses);

    /// <summary>Gets the columns that the question uses, to hand to an inner question.</summary>
    internal HashSet<(TableName Table, string Column, bool AsText)> ColumnUses => _columnUses;

    /// <summary>Gets the columns of numbers that the question compares, sorts or calculates with.</summary>
    internal IReadOnlyCollection<(TableName Table, string Column)> NumberColumns => ColumnsUsed(asText: false);

    /// <summary>Gets the columns of which the question uses the values as the texts that the database writes.</summary>
    internal IReadOnlyCollection<(TableName Table, string Column)> TextColumns => ColumnsUsed(asText: true);

    /// <summary>Notes that the question uses these values as numbers, where the ontology files say that they are numbers.</summary>
    internal void UseAsNumbers(params IEnumerable<BoundTerm> terms)
    {
        foreach (BoundTerm term in terms)
        {
            if (term.Shape is LiteralShape { Language: null } shape && TermComparison.IsNumeric(shape.Datatype ?? term.KnownDatatype))
            {
                NoteNumbers(term);
            }
        }
    }

    /// <summary>
    /// Notes that the question needs numbers here, whatever is known of the values. A column without a datatype can hold
    /// texts, which the database would compare or calculate with in its own way.
    /// </summary>
    internal void NeedNumbers(params IEnumerable<BoundTerm> terms)
    {
        foreach (BoundTerm term in terms)
        {
            if (term.Shape is LiteralShape { Language: null } shape && (shape.Datatype is null || TermComparison.IsNumeric(shape.Datatype)))
            {
                NoteNumbers(term);
            }
        }
    }

    /// <summary>Notes what a comparison needs: what is compared with a number is one too.</summary>
    internal void NoteComparison(BoundTerm left, BoundTerm right)
    {
        UseAsNumbers(left, right);
        if (TermComparison.IsNumber(left))
        {
            NeedNumbers(right);
        }

        if (TermComparison.IsNumber(right))
        {
            NeedNumbers(left);
        }
    }

    // What an inner SELECT calculates is no column of a table.
    private void NoteNumbers(BoundTerm term) => _columnUses.UnionWith(term.Values.OfType<ColumnOperand>()
        .Select(value => OriginOf(value.Column))
        .OfType<(TableName Table, string Column)>()
        .Select(origin => (origin.Table, origin.Column, false)));

    /// <summary>Notes that a text is converted, so that each column that it is made of must hold texts.</summary>
    internal void UseAsText(Operand text)
    {
        switch (text)
        {
            case ColumnOperand value:
                (TableName table, string column) = OriginOf(value.Column)
                    ?? throw new QuestionException("ScOWL does not support xsd:string, or reading a number from a text, on what an inner SELECT calculates yet.");
                _columnUses.Add((table, column, true));
                break;
            case LetterCaseOperand letters:
                UseAsText(letters.Text);
                break;
            case SubstringOperand part:
                UseAsText(part.Text);
                break;
            case ReplacedTextOperand replaced:
                UseAsText(replaced.Text);
                break;
            case JoinedTextOperand joined:
                foreach (Operand part in joined.Parts)
                {
                    UseAsText(part);
                }

                break;
        }
    }

    private IReadOnlyCollection<(TableName Table, string Column)> ColumnsUsed(bool asText) =>
        [.. _columnUses.Where(use => use.AsText == asText).Select(use => (use.Table, use.Column))];

    /// <summary>Finds what a variable is, or null when it has no value here.</summary>
    internal BoundTerm? Find(string variable) => _variables.GetValueOrDefault(variable);

    internal PlanBlock InBranch(int number) => new(_tables, _conditions, _variables, $"{Branch}/{number}", _columnUses);

    /// <summary>Makes sure that no row is there for any of the blocks that were made from this one.</summary>
    internal PlanBlock WithoutAny(IEnumerable<PlanBlock> extensions) =>
        new(_tables, _conditions.Concat(Absences(extensions)), _variables, Branch, _columnUses);

    /// <summary>Makes the condition that holds where no row is there for any of the blocks that were made from this one.</summary>
    internal Condition NoneOf(IEnumerable<PlanBlock> extensions) => Truth.All(Absences(extensions));

    private IEnumerable<NoneExist> Absences(IEnumerable<PlanBlock> extensions) => extensions.Select(extension =>
        new NoneExist([.. extension._tables.Skip(_tables.Count)], [.. extension._conditions.Skip(_conditions.Count)]));

    /// <summary>Starts a block that knows nothing of this one, except which names of tables are taken.</summary>
    internal PlanBlock WithOnlyItsTables() => new(_tables, [], new Dictionary<string, BoundTerm>(), string.Empty, _columnUses);

    /// <summary>
    /// Makes sure that no row is there for any of the blocks that were started by <see cref="WithOnlyItsTables"/> and that
    /// agrees with this one. To agree, two matches need at least one variable that both give a value, and the same value for each.
    /// </summary>
    /// <param name="others">The blocks.</param>
    /// <param name="variables">The variables that count. This block may also know others, from groups around its own.</param>
    internal PlanBlock WithoutAnyLike(IEnumerable<PlanBlock> others, IReadOnlySet<string> variables)
    {
        IEnumerable<NoneExist> absences = others
            .Select(other => other.WhereItAgreesWith(this, variables))
            .OfType<PlanBlock>()
            .Select(other => new NoneExist([.. other._tables.Skip(_tables.Count)], other._conditions));
        return new PlanBlock(_tables, _conditions.Concat(absences), _variables, Branch, _columnUses);
    }

    private PlanBlock? WhereItAgreesWith(PlanBlock first, IReadOnlySet<string> variables)
    {
        string[] shared = [.. _variables.Keys.Where(name => variables.Contains(name) && first._variables.ContainsKey(name))];
        PlanBlock next = new(_tables, _conditions, _variables, Branch, _columnUses);
        foreach (string name in shared)
        {
            next.NoteComparison(first._variables[name], _variables[name]);
        }

        bool canAgree = shared.Length > 0 && shared.All(name => next.RequireSame(first._variables[name], _variables[name]));
        return canAgree ? next : null;
    }

    /// <summary>Finds the column of a table whose values a column holds, or null when an inner SELECT calculates them.</summary>
    internal (TableName Table, string Column)? OriginOf(ColumnReference column) => RelationalQuery.OriginOf(_tables, column);

    /// <summary>Joins the rows of an inner question. Each of its results has a value in every one of them.</summary>
    internal PlanBlock? With(InnerSelect inner)
    {
        PlanBlock next = new(_tables, _conditions, _variables, Branch, _columnUses);
        string alias = $"t{next._tables.Count}";
        next._tables.Add(new TableUse(new TableName(null, "inner"), alias) { Query = inner.Query });
        bool isPossible = inner.Results.All(result => next.Give(result.Name, new BoundTerm(
            result.Shape,
            [.. Enumerable.Range(result.FirstPosition, result.Count).Select(position => new ColumnOperand(new ColumnReference(alias, $"c{position}")))])));
        return isPossible ? next : null;
    }

    /// <summary>Makes a row of a table say what a pattern asks.</summary>
    /// <param name="mapping">Every link to the tables.</param>
    /// <param name="candidate">The table, and how its row says it.</param>
    /// <param name="others">What other blocks use for the same pattern. A statement that one of them makes too is left to it.</param>
    /// <param name="pattern">The pattern.</param>
    internal PlanBlock? With(DatabaseMapping mapping, Candidate candidate, IReadOnlyList<Candidate> others, Pattern pattern)
    {
        PlanBlock next = new(_tables, _conditions, _variables, Branch, _columnUses);
        (BoundTerm subject, BoundTerm? value) = next.AddRow(mapping, candidate);
        bool isPossible = next.Bind(pattern.Subject, subject) && (value is null || next.Bind(pattern.Object, value));
        return isPossible
            ? next.WithoutAny(others.Select(other => next.WithSameStatement(mapping, other, subject, value)).OfType<PlanBlock>())
            : null;
    }

    /// <summary>
    /// Adds a row that makes the same statement in another way: with a fixed term where this block has columns, or the
    /// other way round. The two are in different slots, so the database cannot see that they are the same, and SPARQL
    /// counts a statement once. It gives null where the database can see it, or where no row makes the same statement.
    /// </summary>
    private PlanBlock? WithSameStatement(DatabaseMapping mapping, Candidate other, BoundTerm subject, BoundTerm? value)
    {
        PlanBlock next = new(_tables, _conditions, _variables, Branch, _columnUses);
        (BoundTerm otherSubject, BoundTerm? otherValue) = next.AddRow(mapping, other);
        bool isInOtherSlots = IsFixed(subject) != IsFixed(otherSubject) || IsFixed(value) != IsFixed(otherValue);
        if (!isInOtherSlots)
        {
            return null;
        }

        next.AddHasValues(otherSubject);
        bool canBeSame = next.RequireSame(otherSubject, subject);
        if (canBeSame && value is not null && otherValue is not null)
        {
            next.AddHasValues(otherValue);
            canBeSame = next.RequireSame(otherValue, value);
        }

        return canBeSame ? next : null;
    }

    private static bool IsFixed(BoundTerm? term) => term?.Shape is FixedShape;

    // Gives the subject of the row's statement and, unless the pattern asks for a class, its object. A part of the row
    // that is in neither must still be there, or the row does not make the statement.
    private (BoundTerm Subject, BoundTerm? Object) AddRow(DatabaseMapping mapping, Candidate candidate)
    {
        string row = AddTable(candidate.Map.Table);
        BoundTerm thing = IriOf(candidate.Map.Subject, row);
        if (candidate.Value is null)
        {
            return (thing, null);
        }

        BoundTerm value = ReadValue(mapping, candidate.Value, row) with { KnownDatatype = candidate.KnownDatatype };
        switch (candidate.Role)
        {
            case CandidateRole.Property:
                return (thing, value);
            case CandidateRole.Inverse:
                return (value, thing);
            case CandidateRole.ClassOfThing:
                AddHasValues(value);
                return (thing, null);
            case CandidateRole.ClassOfValue:
                AddHasValues(thing);
                return (value, null);
            default:
                throw new NotSupportedException($"Unknown role {candidate.Role}.");
        }
    }

    /// <summary>Gives variables the values of one row of a list. A variable that has a value already must have the same one.</summary>
    internal PlanBlock? With(IReadOnlyList<string> names, IReadOnlyList<RdfTerm?> row)
    {
        PlanBlock next = new(_tables, _conditions, _variables, Branch, _columnUses);
        bool isPossible = names
            .Zip(row)
            .All(cell => cell.Second is null || next.Give(cell.First, BoundTerm.Of(cell.Second)));
        return isPossible ? next : null;
    }

    /// <summary>Makes an expression hold.</summary>
    /// <param name="filter">The expression.</param>
    /// <param name="absence">What holds where a group of EXISTS has no match for this block.</param>
    internal PlanBlock? With(Filter filter, Func<Group, Condition> absence)
    {
        PlanBlock next = new(_tables, _conditions, _variables, Branch, _columnUses);
        return next.Require(new ExpressionReader(this, absence).Judge(filter.Expression)) ? next : null;
    }

    /// <summary>
    /// Gives a variable the value of an expression. Where that is an error, the variable has no value. Only a row can tell
    /// what IF chooses, or whether a divisor is zero, so each case makes a block for the rows that it is true of.
    /// </summary>
    internal IEnumerable<PlanBlock> With(Assignment assignment)
    {
        foreach (Case found in new ExpressionReader(this).Evaluate(assignment.Value))
        {
            PlanBlock next = new(_tables, _conditions, _variables, Branch, _columnUses);
            if (!next.Require(found.When))
            {
                continue;
            }

            if (found.Value is not null)
            {
                ThrowIfTooLarge(assignment, found.Value);
                next._variables.Add(assignment.Variable, found.Value);
            }

            yield return next;
        }
    }

    /// <summary>Turns the fixed numbers of a variable into numbers that the database gives, where other blocks have those.</summary>
    /// <param name="datatypes">For each variable, the datatypes of the numbers that the database gives.</param>
    /// <param name="toAdd">For each variable that the question only adds up, a number that the database gives. A fixed one may take its datatype.</param>
    internal PlanBlock WithNumbersLike(IReadOnlyDictionary<string, HashSet<string>> datatypes, IReadOnlyDictionary<string, BoundTerm> toAdd) =>
        new(
            _tables,
            _conditions,
            _variables.ToDictionary(
                pair => pair.Key,
                pair => toAdd.TryGetValue(pair.Key, out BoundTerm? other)
                    ? Arithmetic.AsNumberToAdd(pair.Value, other)
                    : Arithmetic.AsNumberOf(pair.Value, datatypes[pair.Key])),
            Branch,
            _columnUses);

    // Each BIND can use the one before it twice, so fifty of them could make a text or a query that fills the memory.
    private static void ThrowIfTooLarge(Assignment assignment, BoundTerm value)
    {
        const int LongestText = 100_000;
        const int MostParts = 1_000;
        bool isTooLarge = value.Shape is FixedShape { Term: Literal literal }
            ? literal.Text.Length > LongestText
            : value.Values.Sum(QuerySize.Of) > MostParts;
        if (isTooLarge)
        {
            throw new QuestionException(!OwnNames.IsWritten(assignment.Variable)
                ? "A value that the question calculates is too large."
                : $"The value that BIND gives ?{assignment.Variable} is too large.");
        }
    }

    private static BoundTerm IriOf(IriTemplate template, string row) => template.Columns.Count == 0
        ? BoundTerm.Of(new Iri(template.Text))
        : new(new IriShape(template), [.. template.Columns.Select(column => new ColumnOperand(new ColumnReference(row, column)))]);

    private string AddTable(TableName table)
    {
        string alias = $"t{_tables.Count}";
        _tables.Add(new TableUse(table, alias));
        return alias;
    }

    private BoundTerm ReadValue(DatabaseMapping mapping, ValueMap value, string row)
    {
        switch (value)
        {
            case ColumnValue column:
                return new BoundTerm(new LiteralShape(column.Datatype, column.Language), [new ColumnOperand(new ColumnReference(row, column.Column))]);
            case ConstantValue constant:
                return BoundTerm.Of(constant.Term);
            case TemplateValue template:
                return IriOf(template.Template, row);
            case LinkValue link:
                TableMap parent = mapping.Find(link.ParentId);
                if (link.Joins.Count == 0)
                {
                    return IriOf(parent.Subject, row);
                }

                string parentRow = AddTable(parent.Table);
                foreach (ColumnPair join in link.Joins)
                {
                    AddEqual(new ColumnReference(row, join.Child), new ColumnReference(parentRow, join.Parent));
                }

                return IriOf(parent.Subject, parentRow);
            default:
                throw new NotSupportedException($"Unknown value map {value.GetType().Name}.");
        }
    }

    private bool Bind(QuestionTerm wanted, BoundTerm found)
    {
        AddHasValues(found);
        if (wanted is Known known)
        {
            BoundTerm fixedTerm = BoundTerm.Of(known.Term);
            NoteComparison(found, fixedTerm);
            return Require(TermComparison.Compare(found, ComparisonOperator.Equal, fixedTerm));
        }

        return Give(((Variable)wanted).Name, found);
    }

    // Where a column is NULL, the row says nothing.
    private void AddHasValues(BoundTerm found)
    {
        foreach (ColumnOperand value in found.Values.Cast<ColumnOperand>())
        {
            Add(new HasValue(value.Column));
        }
    }

    private bool Give(string name, BoundTerm value)
    {
        if (_variables.TryAdd(name, value))
        {
            return true;
        }

        NoteComparison(_variables[name], value);
        return RequireSame(_variables[name], value);
    }

    private bool RequireSame(BoundTerm first, BoundTerm second) =>
        TermComparison.CanBeSame(first, second) && Require(TermComparison.Compare(first, ComparisonOperator.Equal, second));

    /// <summary>Adds what makes something hold, or returns false when it never can.</summary>
    private bool Require(Truth truth) => Require(truth.Holds);

    private bool Require(Condition needed)
    {
        if (Truth.IsNever(needed))
        {
            return false;
        }

        foreach (Condition condition in needed is AllOf all ? all.Conditions : [needed])
        {
            Add(condition);
        }

        return true;
    }

    private void AddEqual(ColumnReference first, ColumnReference second) =>
        Add(new Comparison(new ColumnOperand(first), ComparisonOperator.Equal, new ColumnOperand(second)));

    private void Add(Condition condition)
    {
        if (!_conditions.Contains(condition))
        {
            _conditions.Add(condition);
        }
    }
}
