using ScOWL.Databases.Abstractions;
using ScOWL.Mapping;
using ScOWL.Ontology;
using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>
/// Turns a question in the ontology's terms into a query for tables. It knows no database, and keeps no state
/// between questions, so any number of callers can share one.
/// </summary>
/// <param name="ontology">The classes and properties.</param>
/// <param name="mapping">Where they are in the tables.</param>
public sealed class QuestionPlanner(OntologyModel ontology, DatabaseMapping mapping)
{
    // Each pattern that several tables can answer multiplies the blocks. No useful question comes near this.
    private const int MostBlocks = 500;

    /// <summary>Plans a question.</summary>
    /// <param name="question">The question.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="QuestionException">The question asks for something that no table holds.</exception>
    public QuestionPlan Plan(Question question)
    {
        ArgumentNullException.ThrowIfNull(question);
        ThrowIfAnInnerSelectIsMisplaced(question.Where);
        ThrowIfAVariableIsUnknown(question);

        PlanBlock start = PlanBlock.Start();
        List<PlanBlock> blocks = Extend([start], question.Where);
        if (blocks.Count == 0)
        {
            return CreateEmptyPlan(question);
        }

        UseSortedNumbers(question, blocks);
        return CreatePlan(question, blocks) with { NumberColumns = [.. start.NumberColumns], TextColumns = [.. start.TextColumns] };
    }

    // An inner SELECT stands in the braces of a question, also with braces of its own. Anywhere else, SPARQL's rules and
    // the planner's way from the outside in could give different answers.
    private static void ThrowIfAnInnerSelectIsMisplaced(Group group)
    {
        foreach (GroupElement element in group.Elements)
        {
            switch (element)
            {
                case Alternatives { Branches: [Group only] }:
                    ThrowIfAnInnerSelectIsMisplaced(only);
                    break;
                case Optional optional:
                    ThrowIfItHoldsAnInnerSelect(optional.Group, "OPTIONAL");
                    break;
                case Minus minus:
                    ThrowIfItHoldsAnInnerSelect(minus.Group, "MINUS");
                    break;
                case Alternatives alternatives:
                    foreach (Group branch in alternatives.Branches)
                    {
                        ThrowIfItHoldsAnInnerSelect(branch, "UNION");
                    }

                    break;
            }
        }

        foreach ((Group tested, bool isNegated) in group.TestedGroups())
        {
            ThrowIfItHoldsAnInnerSelect(tested, isNegated ? "NOT EXISTS" : "EXISTS");
        }
    }

    private static void ThrowIfItHoldsAnInnerSelect(Group group, string place)
    {
        bool holdsOne = group.Elements.Any(element => element is SubSelect)
            || group.Elements.Any(element => element is Alternatives { Branches: [Group only] } && only.Elements.Any(inner => inner is SubSelect));
        if (holdsOne)
        {
            throw new QuestionException($"ScOWL does not support an inner SELECT inside {place} yet.");
        }

        ThrowIfAnInnerSelectIsMisplaced(group);
    }

    // Plans an inner question, and refuses what the query around it could not join rightly. Null means that it has no rows.
    private InnerSelect? PlanInner(Question question, HashSet<(TableName Table, string Column, bool AsText)> columnUses)
    {
        ThrowIfAnInnerSelectIsMisplaced(question.Where);
        ThrowIfAVariableIsUnknown(question);

        List<PlanBlock> blocks = Extend([PlanBlock.Start(columnUses)], question.Where);
        bool isOverAll = question.IsGrouped && question.GroupBy.Count == 0;
        if (blocks.Count == 0)
        {
            return isOverAll
                ? throw new QuestionException("No row can match an inner SELECT that calculates without GROUP BY, which ScOWL does not support yet.")
                : null;
        }

        ThrowIfRowsCanRepeat(question, blocks);
        ThrowIfAResultCanBeUnbound(question, blocks, isOverAll);
        UseSortedNumbers(question, blocks);
        QuestionPlan plan = CreatePlan(question, blocks);
        RelationalQuery query = plan.Query!;

        List<InnerResult> results = [];
        foreach (AnswerVariable variable in plan.Variables)
        {
            if (variable.Sources is not [AnswerSource source])
            {
                throw new QuestionException($"The inner SELECT takes ?{variable.Name} from different kinds of columns, which ScOWL does not support yet.");
            }

            if (source.Shape is ChoiceShape)
            {
                throw new QuestionException($"The inner SELECT gives ?{variable.Name} a fixed value from the question or the ontology files, which ScOWL does not support yet.");
            }

            results.Add(new InnerResult(variable.Name, source.Shape, source.FirstPosition, source.Count));
        }

        Output[] outputs = [.. query.Projection.Select(output => output is AggregateOutput { Function: AggregateFunction.Sum or AggregateFunction.Average } total
            ? total with { IsZeroWhenEmpty = true }
            : output)];
        return new InnerSelect(query with { Projection = outputs }, results);
    }

    // SPARQL keeps equal rows of an inner SELECT, and the query around it returns each different row once.
    private static void ThrowIfRowsCanRepeat(Question question, List<PlanBlock> blocks)
    {
        IEnumerable<string> unique = question.IsGrouped ? question.GroupBy : question.Where.Variables();
        bool isEachRowDifferent = question.IsDistinct
            || (unique.All(question.Variables.Contains) && (question.IsGrouped || blocks.Select(block => block.Branch).Distinct().Count() == 1));
        if (!isEachRowDifferent)
        {
            throw new QuestionException(question.IsGrouped
                ? "ScOWL supports an inner SELECT with GROUP BY only when it selects every variable that it groups by, or says DISTINCT."
                : "ScOWL does not support an inner SELECT that can give the same row twice yet. Add DISTINCT or GROUP BY, or select every variable in its braces.");
        }
    }

    // A value that is missing would fit any value around the inner SELECT. A database fits it with none.
    private static void ThrowIfAResultCanBeUnbound(Question question, List<PlanBlock> blocks, bool isOverAll)
    {
        foreach (string name in question.Variables)
        {
            Calculation? calculation = question.Calculations.FirstOrDefault(item => item.Name == name);
            bool isSmallestOrLargest = calculation?.Function is AggregateFunction.Minimum or AggregateFunction.Maximum;
            if (isSmallestOrLargest && isOverAll)
            {
                throw new QuestionException($"ScOWL does not support MIN or MAX without GROUP BY in an inner SELECT yet, because ?{name} has no value when nothing matches.");
            }

            string? needed = calculation is null ? name : isSmallestOrLargest ? calculation.Variable : null;
            if (needed is not null && blocks.Any(block => block.Find(needed) is null))
            {
                throw new QuestionException($"The inner SELECT can leave ?{name} without a value, which ScOWL does not support yet.");
            }
        }
    }

    /// <summary>Lists the columns that the ontology files say hold numbers, whatever the database says.</summary>
    /// <returns>The tables and columns, once each.</returns>
    public IEnumerable<(TableName Table, string Column)> FindNumberColumns() => mapping.Tables
        .SelectMany(map => map.Properties.Select(link => link.Value is ColumnValue { Language: null } value && TermComparison.IsNumeric(value.Datatype ?? FindDatatype(link.Property))
            ? (map.Table, value.Column)
            : ((TableName Table, string Column)?)null))
        .OfType<(TableName Table, string Column)>()
        .Distinct();

    /// <summary>Lists the columns that the mapping gives a datatype, with that datatype.</summary>
    /// <returns>The tables, columns and datatypes, once each.</returns>
    public IEnumerable<(TableName Table, string Column, string Datatype)> FindDatatypeColumns() => mapping.Tables
        .SelectMany(map => map.Properties.Select(link => link.Value is ColumnValue { Datatype: string datatype } value
            ? (map.Table, value.Column, datatype)
            : ((TableName Table, string Column, string Datatype)?)null))
        .OfType<(TableName Table, string Column, string Datatype)>()
        .Distinct();

    // Sorting, and every calculation but counting, needs the numbers themselves.
    private static void UseSortedNumbers(Question question, List<PlanBlock> blocks)
    {
        string[] variables = [.. question.Order.Select(order => order.Variable)
            .Concat(question.Calculations.Concat(question.GroupFilters.Select(filter => filter.Calculation))
                .Where(calculation => calculation.Function != AggregateFunction.Count)
                .Select(calculation => calculation.Variable)
                .OfType<string>())];
        // A total needs numbers, and so does a calculation that HAVING compares with one. ORDER BY, MIN and MAX work on texts too.
        string[] needed = [.. question.Calculations
            .Where(calculation => calculation.Function is AggregateFunction.Sum or AggregateFunction.Average)
            .Concat(question.GroupFilters
                .Where(filter => filter.Calculation.Function != AggregateFunction.Count && TermComparison.IsNumeric(filter.Value.Datatype))
                .Select(filter => filter.Calculation))
            .Concat(question.GroupFilters
                .Select(filter => filter.Calculation)
                .Where(calculation => calculation.Function is AggregateFunction.Sum or AggregateFunction.Average))
            .Select(calculation => calculation.Variable)
            .OfType<string>()];
        foreach (PlanBlock block in blocks)
        {
            block.UseAsNumbers(variables.Select(block.Find).OfType<BoundTerm>());
            block.NeedNumbers(needed.Select(block.Find).OfType<BoundTerm>());
        }
    }

    private List<PlanBlock> Extend(List<PlanBlock> starts, Group group)
    {
        List<PlanBlock> blocks = starts;
        HashSet<string> before = [];
        foreach (GroupElement element in group.Elements)
        {
            IEnumerable<PlanBlock> extended = element switch
            {
                Pattern pattern => ExtendWithPattern(blocks, pattern),
                Assignment assignment => blocks.SelectMany(block => block.With(assignment)),
                Optional optional => blocks.SelectMany(block => ExtendWhereItFits(block, optional.Group)),
                Minus minus => blocks.Select(block => block.WithoutAnyLike(Extend([block.WithOnlyItsTables()], minus.Group), before)),
                ValueList values => blocks.SelectMany(block => ExtendWithEachRow(block, values)),
                SubSelect inner => ExtendWithInnerSelect(blocks, inner),
                Alternatives { Branches: [Group only] } => Extend(blocks, only),
                Alternatives alternatives => alternatives.Branches.SelectMany((branch, number) => Extend(blocks, branch).Select(block => block.InBranch(number))),
                _ => throw new NotSupportedException($"Unknown part {element.GetType().Name}."),
            };
            blocks = extended.Take(MostBlocks + 1).ToList();
            if (blocks.Count > MostBlocks)
            {
                throw new QuestionException($"This question can be answered in more than {MostBlocks} ways. Name more exact classes or properties, or use fewer OPTIONAL parts or values after VALUES.");
            }

            before.UnionWith(element.Variables());
        }

        foreach (MatchCondition filter in group.Filters)
        {
            blocks = filter switch
            {
                Filter expression => blocks.Select(block => block.With(expression, tested => block.NoneOf(Extend([block], tested)))).OfType<PlanBlock>().ToList(),
                NotExists absent => blocks.Select(block => block.WithoutAny(Extend([block], absent.Group))).ToList(),
                _ => throw new NotSupportedException($"Unknown filter {filter.GetType().Name}."),
            };
        }

        return blocks;
    }

    private IEnumerable<PlanBlock> ExtendWithPattern(List<PlanBlock> blocks, Pattern pattern)
    {
        Candidate[] candidates = FindCandidates(pattern);
        return blocks
            .SelectMany(block => candidates.Select((candidate, number) => block.With(mapping, candidate, candidates[..number], pattern)))
            .OfType<PlanBlock>();
    }

    private IEnumerable<PlanBlock> ExtendWithInnerSelect(List<PlanBlock> blocks, SubSelect inner)
    {
        InnerSelect? planned = blocks.Count > 0 ? PlanInner(inner.Question, blocks[0].ColumnUses) : null;
        return planned is null ? [] : blocks.Select(block => block.With(planned)).OfType<PlanBlock>();
    }

    // Two rows can give the same answer, which then counts twice, just as it does when two sides of a UNION give it.
    private static IEnumerable<PlanBlock> ExtendWithEachRow(PlanBlock block, ValueList values) => values.Rows
        .Select((row, number) => values.Rows.Count == 1 ? block.With(values.Names, row) : block.With(values.Names, row)?.InBranch(number))
        .OfType<PlanBlock>();

    private IEnumerable<PlanBlock> ExtendWhereItFits(PlanBlock block, Group group)
    {
        List<PlanBlock> fitting = Extend([block], group);
        return fitting.Append(block.WithoutAny(fitting));
    }

    private static void ThrowIfAGroupIsEmpty(Group group)
    {
        IEnumerable<Group> inner = group.Elements
            .SelectMany(element => element switch
            {
                Optional optional => [optional.Group],
                Minus minus => [minus.Group],
                Alternatives alternatives => alternatives.Branches,
                _ => Enumerable.Empty<Group>(),
            })
            .Concat(group.TestedGroups().Select(tested => tested.Group));
        foreach (Group item in inner)
        {
            ThrowIfAGroupIsEmpty(item);
        }

        if (group.Elements.All(element => element is Optional or Minus or Assignment or ValueList))
        {
            throw new QuestionException("Every pair of braces needs at least one statement that is not in OPTIONAL, MINUS, BIND or VALUES.");
        }
    }

    private static void ThrowIfAVariableIsUnknown(Question question)
    {
        ThrowIfAGroupIsEmpty(question.Where);
        HashSet<string> known = [.. question.Where.Variables()];
        if (!question.Where.Elements.Any(element => element is not Optional && element.Variables().Any(OwnNames.IsWritten)))
        {
            throw new QuestionException("The question needs at least one statement with a variable in it, outside OPTIONAL.");
        }

        GroupScope.Check(question.Where);
        ThrowIfGroupingIsWrong(question, known);
        HashSet<string> results = [.. question.Calculations.Select(calculation => calculation.Name)];
        string? unknown = question.Variables
            .Concat(question.Order.Select(order => order.Variable))
            .Where(name => !results.Contains(name))
            .Concat(question.GroupBy)
            .Concat(question.Calculations.Concat(question.GroupFilters.Select(filter => filter.Calculation)).Select(calculation => calculation.Variable).OfType<string>())
            .FirstOrDefault(name => !known.Contains(name));
        if (unknown is not null)
        {
            throw new QuestionException($"No statement in the question mentions ?{unknown}.");
        }

        string? unsortable = question.Order
            .Select(order => order.Variable)
            .FirstOrDefault(name => question.IsDistinct && !question.Variables.Contains(name));
        if (unsortable is not null)
        {
            throw new QuestionException($"With DISTINCT, ?{unsortable} can sort the answers only if it is one of them.");
        }
    }

    private static void ThrowIfGroupingIsWrong(Question question, HashSet<string> known)
    {
        if (question.GroupFilters.Count > 0 && question.GroupBy.Count == 0)
        {
            throw new QuestionException("HAVING needs GROUP BY.");
        }

        string? reused = question.Calculations
            .Select(calculation => calculation.Name)
            .FirstOrDefault(name => known.Contains(name) || question.Calculations.Count(calculation => calculation.Name == name) > 1);
        if (reused is not null)
        {
            throw new QuestionException($"The result name ?{reused} is already used. Choose another one after AS.");
        }

        string? ungrouped = question.Variables
            .Concat(question.Order.Select(order => order.Variable))
            .FirstOrDefault(name => question.IsGrouped && known.Contains(name) && !question.GroupBy.Contains(name));
        if (ungrouped is not null)
        {
            throw new QuestionException($"With a calculation or GROUP BY, ?{ungrouped} can be answered or sorted by only if it is in GROUP BY.");
        }
    }

    private Candidate[] FindCandidates(Pattern pattern)
    {
        bool isAboutAClass = pattern.Predicate == Vocabulary.RdfType;
        if (isAboutAClass && pattern.Object is not Known { Term: Iri })
        {
            throw new QuestionException("ScOWL does not support asking for the class of a thing yet. Name the class after 'a'.");
        }

        (string iri, Candidate[] candidates) = pattern.Object is Known { Term: Iri wantedClass } && isAboutAClass
            ? (wantedClass.Value, FindRowsOfClass(wantedClass.Value))
            : (pattern.Predicate, FindRowsWithProperty(pattern.Predicate));
        return candidates.Length > 0
            ? candidates
            : throw new QuestionException($"The ontology files link no table to {ontology.NameOf(iri)} <{iri}>.");
    }

    // A row of a more exact class answers too: every store is a customer when the ontology says so. So does whatever has
    // a property whose rdfs:domain is such a class, and every value of one whose rdfs:range is.
    private Candidate[] FindRowsOfClass(string iri)
    {
        IReadOnlyList<string> wanted = ontology.ClassAndKindsOf(iri);
        IEnumerable<Candidate> ofTables = mapping.Tables
            .Where(map => IsIn(map, wanted))
            .Select(map => new Candidate(map, null, CandidateRole.ClassOfThing));

        // Read backwards, the subject of a property is the value in the row, and its object is the row's thing.
        IEnumerable<Candidate> ofProperties = FindLinks(ontology.PropertiesWithDomainIn(wanted))
            .Select(found => (found.Map, found.Value, IsValue: found.IsInverted))
            .Concat(FindLinks(ontology.PropertiesWithRangeIn(wanted)).Select(found => (found.Map, found.Value, IsValue: !found.IsInverted)))
            .Where(found => found.IsValue
                ? IsThing(found.Value) && !LeadsToARowIn(found.Map, found.Value, wanted)
                : !IsIn(found.Map, wanted))
            .Select(found => new Candidate(found.Map, found.Value, found.IsValue ? CandidateRole.ClassOfValue : CandidateRole.ClassOfThing))
            .Distinct();
        return [.. ofTables, .. ofProperties];
    }

    private Candidate[] FindRowsWithProperty(string iri) => ontology.PropertyStatementsOf(iri)
        .SelectMany(wanted => FindLinks(wanted).Select(found => new Candidate(
            found.Map,
            found.Value,
            found.IsInverted ? CandidateRole.Inverse : CandidateRole.Property,
            found.IsInverted ? null : FindDatatype(wanted.Iri) ?? FindDatatype(iri))))
        .ToArray();

    private IEnumerable<(TableMap Map, ValueMap Value, bool IsInverted)> FindLinks(IEnumerable<string> properties) =>
        properties.SelectMany(ontology.PropertyStatementsOf).SelectMany(FindLinks);

    // Read backwards, only a value that is a thing says something: a text can have no property.
    private IEnumerable<(TableMap Map, ValueMap Value, bool IsInverted)> FindLinks(PropertyDirection wanted) => mapping.Tables
        .SelectMany(map => map.Properties
            .Where(link => link.Property == wanted.Iri && (!wanted.IsInverted || IsThing(link.Value)))
            .Select(link => (map, link.Value, wanted.IsInverted)));

    private static bool IsThing(ValueMap value) => value is TemplateValue or LinkValue or ConstantValue { Term: Iri };

    private static bool IsIn(TableMap map, IReadOnlyList<string> classes) => map.Classes.Any(classes.Contains);

    // A join finds a row of the other table, and that table's class answers for it already.
    private bool LeadsToARowIn(TableMap map, ValueMap value, IReadOnlyList<string> classes) =>
        value is LinkValue link
        && mapping.Find(link.ParentId) is TableMap parent
        && (link.Joins.Count > 0 || parent.Table == map.Table)
        && IsIn(parent, classes);

    private string? FindDatatype(string property) =>
        Arithmetic.DatatypeAmong(ontology.Properties.Where(item => item.Iri == property).SelectMany(item => item.Ranges));

    private static (TableName Table, string Column)[] ColumnsOf(string? variable, List<PlanBlock> blocks) => variable is null
        ? []
        : [.. blocks
            .SelectMany(block => block.Find(variable)?.Values.OfType<ColumnOperand>().Select(value => block.OriginOf(value.Column)) ?? [])
            .OfType<(TableName Table, string Column)>()
            .Distinct()];

    private static QuestionPlan CreatePlan(Question question, List<PlanBlock> found)
    {
        List<PlanBlock> blocks = AlignNumbers(question, found);

        // The answers to the patterns are a set, so the blocks must carry every variable, not only those asked for.
        SlotGroup[] groups = AssignSlots(question.Where.Variables(), blocks);

        List<Output> projection = [];
        List<AnswerVariable> answers = [];
        foreach (string name in question.Variables)
        {
            if (question.Calculations.FirstOrDefault(item => item.Name == name) is Calculation calculation)
            {
                TermShape shape = ShapeOf(calculation, groups);
                AnswerSource calculated = new(shape, projection.Count, 1) { Columns = ColumnsOf(calculation.Variable, blocks) };
                answers.Add(new AnswerVariable(name, [calculated], WhenNothingMatches(calculation)));
                projection.Add(CreateOutput(calculation, groups, blocks));
                continue;
            }

            List<AnswerSource> sources = [];
            foreach (SlotGroup group in groups.Where(group => group.Variable == name))
            {
                sources.Add(new AnswerSource(group.Shape, projection.Count, group.Count) { Columns = ColumnsOf(name, blocks) });
                projection.AddRange(group.Slots.Select(slot => new SlotOutput(slot)));
            }

            answers.Add(new AnswerVariable(name, sources));
        }

        OutputOrder[] order = question.Order
            .SelectMany(item => OutputsOf(item.Variable, question, groups, blocks).Select(output => new OutputOrder(output, item.IsDescending)))
            .DistinctBy(item => item.Output)
            .ToArray();
        int[]? grouping = question.IsGrouped
            ? groups.Where(group => question.GroupBy.Contains(group.Variable)).SelectMany(group => group.Slots).ToArray()
            : null;
        string[] branches = blocks.Select(block => block.Branch).Distinct().ToArray();
        SelectBlock[] selects = blocks
            .Select(block => new SelectBlock(
                block.Tables,
                block.Conditions,
                [.. groups.SelectMany(group => group.Fill(block)), .. branches.Length > 1 ? [new ConstantSlot(Array.IndexOf(branches, block.Branch))] : Array.Empty<Slot>()]))
            .ToArray();
        GroupCondition[] groupConditions = question.GroupFilters
            .Select(filter => CreateGroupCondition(filter, groups, blocks))
            .ToArray();

        // The SQL repeats an inner SELECT in every block around it, so inner ones inside each other multiply.
        if (selects.Sum(CountBlocks) > MostBlocks)
        {
            throw new QuestionException($"This question and its inner SELECTs are answered in more than {MostBlocks} ways together. Name more exact classes or properties, or use fewer inner SELECTs inside each other.");
        }

        return new QuestionPlan(new RelationalQuery(selects, projection, grouping, groupConditions, question.IsDistinct, order, question.Offset, question.Limit), answers, AlwaysHasAnAnswer(question));
    }

    private static int CountBlocks(SelectBlock block) =>
        1 + block.Tables.Sum(use => use.Query?.Blocks.Sum(CountBlocks) ?? 0);

    // In SUM(COALESCE(?price, 0)), the 0 must share a slot with the prices. In a slot of its own, nothing could add them up.
    private static List<PlanBlock> AlignNumbers(Question question, List<PlanBlock> blocks)
    {
        Dictionary<string, HashSet<string>> datatypes = question.Where.Variables().ToDictionary(
            variable => variable,
            variable => blocks.Select(block => (block.Find(variable)?.Shape as LiteralShape)?.Datatype).OfType<string>().Where(TermComparison.IsNumeric).ToHashSet());
        Dictionary<string, BoundTerm> toAdd = [];
        foreach (string variable in FindOnlyAdded(question))
        {
            BoundTerm[] numbers = [.. blocks.Select(block => block.Find(variable)).OfType<BoundTerm>().Where(Arithmetic.IsNumberOfTheDatabase).DistinctBy(term => term.Shape)];
            if (numbers is [BoundTerm only])
            {
                toAdd.Add(variable, only);
            }
        }

        return [.. blocks.Select(block => block.WithNumbersLike(datatypes, toAdd))];
    }

    // For a total or an average, 0 and 0.0 are the same. Everything else can show which of the two it was.
    private static HashSet<string> FindOnlyAdded(Question question)
    {
        ILookup<bool, string> variables = question.Calculations
            .Concat(question.GroupFilters.Select(filter => filter.Calculation))
            .Where(calculation => calculation.Variable is not null)
            .ToLookup(
                calculation => calculation is { Function: AggregateFunction.Sum or AggregateFunction.Average, IsDistinct: false },
                calculation => calculation.Variable!);
        return [.. variables[true].Except(variables[false]).Except(question.GroupBy)];
    }

    // Asking how many there are has an answer when there are none: 0.
    private static bool AlwaysHasAnAnswer(Question question) =>
        question.IsGrouped && question.GroupBy.Count == 0 && question.Offset == 0 && question.Limit != 0;

    private static QuestionPlan CreateEmptyPlan(Question question)
    {
        AnswerVariable[] variables = question.Variables
            .Select(name => question.Calculations.FirstOrDefault(item => item.Name == name))
            .Zip(question.Variables, (calculation, name) => new AnswerVariable(name, [], calculation is null ? null : WhenNothingMatches(calculation)))
            .ToArray();
        return new QuestionPlan(null, variables, AlwaysHasAnAnswer(question));
    }

    // SPARQL gives these three the value 0 for an empty group. The smallest and largest of nothing have no value.
    private static Literal? WhenNothingMatches(Calculation calculation) =>
        calculation.Function is AggregateFunction.Minimum or AggregateFunction.Maximum ? null : new Literal("0", Vocabulary.XsdInteger);

    private static IEnumerable<Output> OutputsOf(string name, Question question, SlotGroup[] groups, List<PlanBlock> blocks) =>
        question.Calculations.FirstOrDefault(item => item.Name == name) is Calculation calculation
            ? [CreateOutput(calculation, groups, blocks)]
            : groups.Where(group => group.Variable == name).SelectMany(group => group.Slots).Select(slot => new SlotOutput(slot));

    private static Output CreateOutput(Calculation calculation, SlotGroup[] groups, List<PlanBlock> blocks) =>
        IsRowCount(calculation, blocks)
            ? new RowCountOutput()
            : new AggregateOutput(calculation.Function, FindSlots(calculation, groups).FirstSlot, calculation.IsDistinct);

    private static bool IsRowCount(Calculation calculation, List<PlanBlock> blocks)
    {
        bool isPlainCount = calculation is { Function: AggregateFunction.Count, IsDistinct: false };
        return isPlainCount && (calculation.Variable is null || blocks.All(block => block.Find(calculation.Variable) is not null));
    }

    private static GroupCondition CreateGroupCondition(GroupFilter filter, SlotGroup[] groups, List<PlanBlock> blocks)
    {
        TermShape shape = ShapeOf(filter.Calculation, groups);
        return shape is LiteralShape literal && TermComparison.AreComparable(literal, filter.Value.Datatype, filter.Value.Language)
            ? new GroupCondition(CreateOutput(filter.Calculation, groups, blocks), filter.Operator, new ValueOperand(TermComparison.ToDatabaseValue(filter.Value)), TermComparison.AreMoments(literal.Datatype, filter.Value.Datatype))
            : throw new QuestionException($"HAVING compares a calculation with {filter.Value}, which is of another kind.");
    }

    private static TermShape ShapeOf(Calculation calculation, SlotGroup[] groups)
    {
        if (calculation.Function == AggregateFunction.Count)
        {
            return new LiteralShape(Vocabulary.XsdInteger, Language: null);
        }

        SlotGroup slot = FindSlots(calculation, groups);
        if (slot.Shape is ChoiceShape)
        {
            throw new QuestionException($"{NameOf(calculation)} is a fixed value from the question or the ontology files. Only COUNT works on it.");
        }

        if (slot.Shape is not LiteralShape shape)
        {
            throw new QuestionException($"{NameOf(calculation)} stands for things, not values. Only COUNT works on things.");
        }

        if (calculation.Function is AggregateFunction.Minimum or AggregateFunction.Maximum)
        {
            return shape;
        }

        bool canBeNumber = shape.Language is null && (shape.Datatype is null || TermComparison.IsNumeric(shape.Datatype));
        if (!canBeNumber)
        {
            throw new QuestionException($"{NameOf(calculation)} does not hold numbers, so it has no total or average.");
        }

        // A total of xsd:byte values can be too large for an xsd:byte, so it gets the general datatype.
        string? general = NumberDatatypes.GeneralOf(shape.Datatype);
        bool isAverageOfWholeNumbers = calculation.Function == AggregateFunction.Average && general == Vocabulary.XsdInteger;
        return shape with { Datatype = isAverageOfWholeNumbers ? Vocabulary.XsdDecimal : general };
    }

    private static SlotGroup FindSlots(Calculation calculation, SlotGroup[] groups)
    {
        SlotGroup[] found = groups.Where(group => group.Variable == calculation.Variable).ToArray();

        // To count things, one of their columns is enough, unless equal things must count once.
        bool canUseFirstColumn = calculation is { Function: AggregateFunction.Count, IsDistinct: false };
        return found is [SlotGroup only] && (only.Count == 1 || canUseFirstColumn)
            ? only
            : throw new QuestionException($"{NameOf(calculation)} takes its values from different kinds of columns, and ScOWL cannot calculate over them together yet.");
    }

    // A calculation that stands inside another one, as in SUM(?a * ?b), has a name that the question does not know.
    private static string NameOf(Calculation calculation) => calculation.Variable is string name && !OwnNames.IsWritten(name)
        ? $"What stands in {WordOf(calculation.Function)}(...)"
        : $"?{calculation.Variable}";

    private static string WordOf(AggregateFunction function) => function switch
    {
        AggregateFunction.Count => "COUNT",
        AggregateFunction.Sum => "SUM",
        AggregateFunction.Average => "AVG",
        AggregateFunction.Minimum => "MIN",
        AggregateFunction.Maximum => "MAX",
        _ => throw new NotSupportedException($"Unknown function {function}."),
    };

    // Each shape that a variable takes in any block gets slots of its own, so that texts and numbers never share a column.
    // Its fixed terms share one slot, which holds a number for each of them.
    private static SlotGroup[] AssignSlots(IReadOnlyList<string> variables, List<PlanBlock> blocks)
    {
        List<SlotGroup> groups = [];
        int nextSlot = 0;
        foreach (string variable in variables)
        {
            foreach (PlanBlock block in blocks)
            {
                bool isNew = block.Find(variable) is BoundTerm found && !groups.Any(group => group.Variable == variable && group.Takes(found));
                if (isNew)
                {
                    SlotGroup group = CreateSlotGroup(variable, block, nextSlot, blocks);
                    groups.Add(group);
                    nextSlot += group.Count;
                }
            }
        }

        // A variable that no block can give a value still needs a slot, which stays empty. Its type does not matter.
        foreach (string variable in variables.Where(variable => groups.All(group => group.Variable != variable)).ToArray())
        {
            groups.Add(new SlotGroup(variable, new LiteralShape(null, null), nextSlot++, [new EmptyTextSlot()]));
        }

        return [.. groups];
    }

    private static SlotGroup CreateSlotGroup(string variable, PlanBlock block, int firstSlot, List<PlanBlock> blocks)
    {
        BoundTerm term = block.Find(variable)!;
        if (term.Shape is not FixedShape)
        {
            return new SlotGroup(variable, term.Shape, firstSlot, [.. term.Values.Select(value => EmptySlotLike(value, block))]);
        }

        RdfTerm[] terms = blocks
            .Select(other => (other.Find(variable)?.Shape as FixedShape)?.Term)
            .OfType<RdfTerm>()
            .Distinct()
            .Order(Comparer<RdfTerm>.Create(TermComparison.CompareForOrder))
            .ToArray();
        return new SlotGroup(variable, new ChoiceShape(terms), firstSlot, [new ConstantSlot(null)]);
    }

    private static Slot EmptySlotLike(Operand value, PlanBlock block) => value switch
    {
        ColumnOperand { Column: ColumnReference column } => block.OriginOf(column) is (TableName table, string name) ? new EmptySlot(table, name) : new EmptyTextSlot(),
        NumberOperand number => new EmptyNumberSlot(number.Kind),
        _ => new EmptyTextSlot(),
    };

    private static Slot SlotFor(Operand value) => value switch
    {
        ColumnOperand column => new ColumnSlot(column.Column),
        NumberOperand number => new NumberSlot(number),
        _ => new TextSlot(value),
    };

    /// <summary>The slots of one shape of one variable, and what to put into them in a block without a value of that shape.</summary>
    private sealed record SlotGroup(string Variable, TermShape Shape, int FirstSlot, IReadOnlyList<Slot> Empty)
    {
        internal int Count => Empty.Count;

        internal IEnumerable<int> Slots => Enumerable.Range(FirstSlot, Count);

        internal bool Takes(BoundTerm term) => (Shape, term.Shape) switch
        {
            (ChoiceShape, FixedShape) => true,
            (IriShape first, IriShape second) => first.Template.HasSameShapeAs(second.Template),
            _ => Shape == term.Shape,
        };

        internal IEnumerable<Slot> Fill(PlanBlock block)
        {
            if (block.Find(Variable) is not BoundTerm term || !Takes(term))
            {
                return Empty;
            }

            return Shape is ChoiceShape choice
                ? [new ConstantSlot(choice.Terms.TakeWhile(candidate => candidate != ((FixedShape)term.Shape).Term).Count())]
                : term.Values.Select(SlotFor);
        }
    }
}
