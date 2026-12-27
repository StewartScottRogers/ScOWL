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
        ThrowIfAVariableIsUnknown(question);

        List<PlanBlock> blocks = [PlanBlock.Empty];
        foreach (Pattern pattern in question.Patterns)
        {
            (TableMap Map, ValueMap? Value)[] candidates = FindCandidates(pattern);
            blocks = blocks
                .SelectMany(block => candidates.Select(candidate => block.With(mapping, candidate.Map, candidate.Value, pattern)))
                .OfType<PlanBlock>()
                .Take(MostBlocks + 1)
                .ToList();
            if (blocks.Count > MostBlocks)
            {
                throw new QuestionException($"This question can be answered in more than {MostBlocks} ways. Name more exact classes or properties.");
            }
        }

        foreach (Filter filter in question.Filters)
        {
            blocks = blocks.Select(block => block.With(filter)).OfType<PlanBlock>().ToList();
        }

        return blocks.Count == 0
            ? CreateEmptyPlan(question)
            : CreatePlan(question, blocks);
    }

    private static void ThrowIfAVariableIsUnknown(Question question)
    {
        HashSet<string> known = question.Patterns
            .SelectMany(pattern => new[] { pattern.Subject, pattern.Object })
            .OfType<Variable>()
            .Select(variable => variable.Name)
            .ToHashSet();
        if (known.Count == 0)
        {
            throw new QuestionException("The question needs at least one statement with a variable in it.");
        }

        ThrowIfGroupingIsWrong(question, known);
        HashSet<string> results = [.. question.Calculations.Select(calculation => calculation.Name)];
        string? unknown = question.Variables
            .Concat(question.Order.Select(order => order.Variable))
            .Where(name => !results.Contains(name))
            .Concat(question.GroupBy)
            .Concat(question.Calculations.Select(calculation => calculation.Variable).OfType<string>())
            .Concat(question.Filters.SelectMany(filter => new[] { filter.Left, filter.Right }).OfType<Variable>().Select(variable => variable.Name))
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

    private (TableMap Map, ValueMap? Value)[] FindCandidates(Pattern pattern)
    {
        bool isAboutAClass = pattern.Predicate == Vocabulary.RdfType;
        if (isAboutAClass && pattern.Object is not Known { Term: Iri })
        {
            throw new QuestionException("ScOWL does not support asking for the class of a thing yet. Name the class after 'a'.");
        }

        (string iri, (TableMap, ValueMap?)[] candidates) = pattern.Object is Known { Term: Iri wantedClass } && isAboutAClass
            ? (wantedClass.Value, FindRowsOfClass(wantedClass.Value))
            : (pattern.Predicate, FindRowsWithProperty(pattern.Predicate));
        return candidates.Length > 0
            ? candidates
            : throw new QuestionException($"The ontology files link no table to {ontology.NameOf(iri)} <{iri}>.");
    }

    // A row of a more exact class answers too: every store is a customer when the ontology says so.
    private (TableMap, ValueMap?)[] FindRowsOfClass(string iri)
    {
        IReadOnlyList<string> wanted = ontology.ClassAndKindsOf(iri);
        return mapping.Tables
            .Where(map => map.Classes.Any(wanted.Contains))
            .Select(map => (map, (ValueMap?)null))
            .ToArray();
    }

    private (TableMap, ValueMap?)[] FindRowsWithProperty(string iri)
    {
        IReadOnlyList<string> wanted = ontology.PropertyAndKindsOf(iri);
        return mapping.Tables
            .SelectMany(map => map.Properties
                .Where(property => wanted.Contains(property.Property))
                .Select(property => (map, (ValueMap?)property.Value)))
            .ToArray();
    }

    private static QuestionPlan CreatePlan(Question question, List<PlanBlock> blocks)
    {
        // The answers to the patterns are a set, so the blocks must carry every variable, not only those asked for.
        string[] variables = question.Patterns
            .SelectMany(pattern => new[] { pattern.Subject, pattern.Object })
            .OfType<Variable>()
            .Select(variable => variable.Name)
            .Distinct()
            .ToArray();
        SlotGroup[] groups = AssignSlots(variables, blocks);

        List<Output> projection = [];
        List<AnswerVariable> answers = [];
        foreach (string name in question.Variables)
        {
            if (question.Calculations.FirstOrDefault(item => item.Name == name) is Calculation calculation)
            {
                TermShape shape = ShapeOf(calculation, groups);
                answers.Add(new AnswerVariable(name, [new AnswerSource(shape, projection.Count, 1)], WhenNothingMatches(calculation)));
                projection.Add(CreateOutput(calculation, groups));
                continue;
            }

            List<AnswerSource> sources = [];
            foreach (SlotGroup group in groups.Where(group => group.Variable == name))
            {
                sources.Add(new AnswerSource(group.Shape, projection.Count, group.Count));
                projection.AddRange(group.Slots.Select(slot => new SlotOutput(slot)));
            }

            answers.Add(new AnswerVariable(name, sources));
        }

        OutputOrder[] order = question.Order
            .SelectMany(item => OutputsOf(item.Variable, question, groups).Select(output => new OutputOrder(output, item.IsDescending)))
            .DistinctBy(item => item.Output)
            .ToArray();
        int[]? grouping = question.IsGrouped
            ? groups.Where(group => question.GroupBy.Contains(group.Variable)).SelectMany(group => group.Slots).ToArray()
            : null;
        SelectBlock[] selects = blocks
            .Select(block => new SelectBlock(block.Tables, block.Conditions, [.. groups.SelectMany(group => group.Fill(block))]))
            .ToArray();
        return new QuestionPlan(new RelationalQuery(selects, projection, grouping, question.IsDistinct, order, question.Offset, question.Limit), answers, AlwaysHasAnAnswer(question));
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

    private static IEnumerable<Output> OutputsOf(string name, Question question, SlotGroup[] groups) =>
        question.Calculations.FirstOrDefault(item => item.Name == name) is Calculation calculation
            ? [CreateOutput(calculation, groups)]
            : groups.Where(group => group.Variable == name).SelectMany(group => group.Slots).Select(slot => new SlotOutput(slot));

    private static Output CreateOutput(Calculation calculation, SlotGroup[] groups) =>
        IsRowCount(calculation)
            ? new RowCountOutput()
            : new AggregateOutput(calculation.Function, FindOnlySlot(calculation, groups).FirstSlot, calculation.IsDistinct);

    // Every variable has a value in every match, so counting a variable is counting matches.
    private static bool IsRowCount(Calculation calculation) =>
        calculation is { Function: AggregateFunction.Count, IsDistinct: false };

    private static TermShape ShapeOf(Calculation calculation, SlotGroup[] groups)
    {
        if (calculation.Function == AggregateFunction.Count)
        {
            return new LiteralShape(Vocabulary.XsdInteger, Language: null);
        }

        SlotGroup slot = FindOnlySlot(calculation, groups);
        if (slot.Shape is not LiteralShape shape)
        {
            throw new QuestionException($"?{calculation.Variable} stands for things, not values. Only COUNT works on things.");
        }

        if (calculation.Function is AggregateFunction.Minimum or AggregateFunction.Maximum)
        {
            return shape;
        }

        bool canBeNumber = shape.Language is null && (shape.Datatype is null || PlanBlock.IsNumeric(shape.Datatype));
        if (!canBeNumber)
        {
            throw new QuestionException($"?{calculation.Variable} does not hold numbers, so it has no total or average.");
        }

        bool isAverageOfWholeNumbers = calculation.Function == AggregateFunction.Average && shape.Datatype == Vocabulary.XsdInteger;
        return isAverageOfWholeNumbers ? shape with { Datatype = Vocabulary.XsdDecimal } : shape;
    }

    private static SlotGroup FindOnlySlot(Calculation calculation, SlotGroup[] groups)
    {
        SlotGroup[] found = groups.Where(group => group.Variable == calculation.Variable).ToArray();
        return found is [{ Count: 1 } only]
            ? only
            : throw new QuestionException($"The values of ?{calculation.Variable} come from different kinds of columns, and ScOWL cannot calculate over them together yet.");
    }

    // Each shape that a variable takes in any block gets slots of its own, so that texts and numbers never share a column.
    private static SlotGroup[] AssignSlots(string[] variables, List<PlanBlock> blocks)
    {
        List<SlotGroup> groups = [];
        int nextSlot = 0;
        foreach (string variable in variables)
        {
            foreach (PlanBlock block in blocks)
            {
                BoundTerm term = block.Find(variable);
                bool isKnown = groups.Any(group => group.Variable == variable && AreSame(group.Shape, term.Shape));
                if (!isKnown)
                {
                    TableName[] tables = term.Columns.Select(block.TableOf).ToArray();
                    groups.Add(new SlotGroup(variable, term.Shape, nextSlot, term.Columns, tables));
                    nextSlot += term.Columns.Count;
                }
            }
        }

        return [.. groups];
    }

    private static bool AreSame(TermShape first, TermShape second) =>
        first is IriShape firstIri && second is IriShape secondIri
            ? firstIri.Template.HasSameShapeAs(secondIri.Template)
            : first == second;

    /// <summary>The slots of one shape of one variable, and where one block gets them from.</summary>
    private sealed record SlotGroup(string Variable, TermShape Shape, int FirstSlot, IReadOnlyList<ColumnReference> Columns, IReadOnlyList<TableName> ColumnTables)
    {
        internal int Count => Columns.Count;

        internal IEnumerable<int> Slots => Enumerable.Range(FirstSlot, Count);

        internal IEnumerable<Slot> Fill(PlanBlock block)
        {
            BoundTerm term = block.Find(Variable);
            return AreSame(term.Shape, Shape)
                ? term.Columns.Select(column => new ColumnSlot(column))
                : Columns.Zip(ColumnTables, (column, table) => new EmptySlot(table, column.Column));
        }
    }
}
