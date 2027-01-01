namespace ScOWL.Databases.Abstractions;

/// <summary>
/// A question in the terms of tables, which belongs to no one database. Its blocks are alternatives: the answer is every
/// different row that any of them gives. Each row has the same slots, and the projection says what to return of them.
/// </summary>
/// <param name="Blocks">The alternatives. There is at least one.</param>
/// <param name="Projection">What to return, in order. There is at least one.</param>
/// <param name="Grouping">
/// Null to return every row. Otherwise, the slots whose equal values make rows one group, and one row is returned for each
/// group. An empty list makes all rows one group, which is there even without any row.
/// </param>
/// <param name="IsDistinct">Whether rows that are equal after the projection are returned once.</param>
/// <param name="GroupConditions">What must hold for a group to be returned. There are none without <paramref name="Grouping"/>.</param>
/// <param name="Order">What to sort by, the most important first. Null is smaller than every value.</param>
/// <param name="Offset">How many rows to skip.</param>
/// <param name="Limit">The most rows to return, or null for all of them.</param>
public sealed record RelationalQuery(
    IReadOnlyList<SelectBlock> Blocks,
    IReadOnlyList<Output> Projection,
    IReadOnlyList<int>? Grouping,
    IReadOnlyList<GroupCondition> GroupConditions,
    bool IsDistinct,
    IReadOnlyList<OutputOrder> Order,
    long Offset,
    long? Limit)
{
    /// <summary>Finds a column that fills a slot, or that has the type of the slot.</summary>
    /// <param name="slot">The slot's number, from 0.</param>
    /// <returns>The table and column, or null when the slot holds a number that no column gives.</returns>
    public (TableName Table, string Column)? ColumnOf(int slot) => Blocks[0].Slots[slot] switch
    {
        ColumnSlot filled => OriginOf(Blocks[0].Tables, filled.Column),
        EmptySlot empty => (empty.Table, empty.Column),
        _ => null,
    };

    /// <summary>Finds what an inner query returns as the value of a slot.</summary>
    /// <param name="slot">The slot's number, from 0.</param>
    /// <returns>The inner query and what it returns, or null when the slot is not filled by an inner query.</returns>
    public (RelationalQuery Query, Output Output)? InnerOf(int slot) =>
        Blocks[0].Slots[slot] is ColumnSlot filled ? InnerOf(Blocks[0].Tables, filled.Column) : null;

    /// <summary>Finds what an inner query returns as a column.</summary>
    /// <param name="tables">The tables that the column's alias is one of. The first with it counts.</param>
    /// <param name="column">The column.</param>
    /// <returns>The inner query and what it returns, or null for a column of a table.</returns>
    public static (RelationalQuery Query, Output Output)? InnerOf(IEnumerable<TableUse> tables, ColumnReference column)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(column);
        return tables.First(use => use.Alias == column.Alias).Query is RelationalQuery query
            ? (query, query.Projection[int.Parse(column.Column.AsSpan(1), System.Globalization.CultureInfo.InvariantCulture)])
            : null;
    }

    /// <summary>
    /// Finds the column of a table whose values a column holds. That is the column itself, unless an inner query gives it.
    /// </summary>
    /// <param name="tables">The tables that the column's alias is one of. The first with it counts.</param>
    /// <param name="column">The column.</param>
    /// <returns>The table and column, or null when an inner query calculates the values.</returns>
    public static (TableName Table, string Column)? OriginOf(IEnumerable<TableUse> tables, ColumnReference column)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(column);
        TableUse use = tables.First(item => item.Alias == column.Alias);
        if (InnerOf([use], column) is not (RelationalQuery query, Output output))
        {
            return (use.Table, column.Column);
        }

        return output switch
        {
            SlotOutput plain => query.ColumnOf(plain.Slot),
            AggregateOutput { Function: AggregateFunction.Minimum or AggregateFunction.Maximum } aggregate => query.ColumnOf(aggregate.Slot),
            _ => null,
        };
    }
}

/// <summary>One alternative: tables joined by conditions that must all hold.</summary>
/// <param name="Tables">The tables.</param>
/// <param name="Conditions">The conditions.</param>
/// <param name="Slots">What goes into each slot.</param>
public sealed record SelectBlock(IReadOnlyList<TableUse> Tables, IReadOnlyList<Condition> Conditions, IReadOnlyList<Slot> Slots);

/// <summary>A table in a block. The same table can be there more than once.</summary>
/// <param name="Table">The table.</param>
/// <param name="Alias">Its name in this block: letters and digits only.</param>
public sealed record TableUse(TableName Table, string Alias)
{
    /// <summary>
    /// Gets the query whose rows this is, instead of a table's. Its columns are <c>c0</c>, <c>c1</c> and so on, one for each
    /// thing that it returns. It has no order, offset or limit. <see cref="Table"/> then names no table of the database.
    /// </summary>
    public RelationalQuery? Query { get; init; }
}

/// <summary>A column of a table in a block.</summary>
/// <param name="Alias">The table's alias.</param>
/// <param name="Column">The column.</param>
public sealed record ColumnReference(string Alias, string Column);

/// <summary>What a block puts into a slot.</summary>
public abstract record Slot;

/// <summary>The value of a column.</summary>
/// <param name="Column">The column.</param>
public sealed record ColumnSlot(ColumnReference Column) : Slot;

/// <summary>Nothing, because another block fills this slot. It must still be of the same type as this column.</summary>
/// <param name="Table">The table of a column that fills the slot elsewhere.</param>
/// <param name="Column">That column.</param>
public sealed record EmptySlot(TableName Table, string Column) : Slot;

/// <summary>The same number in every row of the block. It keeps equal rows of two blocks apart, or stands for a fixed value.</summary>
/// <param name="Number">The number, or null when only other blocks have one.</param>
public sealed record ConstantSlot(int? Number) : Slot;

/// <summary>A text that the database makes from other values.</summary>
/// <param name="Text">How to make it: a <see cref="LetterCaseOperand"/>, a <see cref="JoinedTextOperand"/>, a <see cref="SubstringOperand"/> or a
/// <see cref="ReplacedTextOperand"/>.</param>
public sealed record TextSlot(Operand Text) : Slot;

/// <summary>Nothing, because another block fills this slot with a <see cref="TextSlot"/>, or no block fills it.</summary>
public sealed record EmptyTextSlot : Slot;

/// <summary>A number that the database works out.</summary>
/// <param name="Number">How to work it out.</param>
public sealed record NumberSlot(NumberOperand Number) : Slot;

/// <summary>Nothing, because another block fills this slot with a <see cref="NumberSlot"/>.</summary>
/// <param name="Kind">The kind of that number.</param>
public sealed record EmptyNumberSlot(NumberKind Kind) : Slot;

/// <summary>Something to return, or to sort by.</summary>
public abstract record Output;

/// <summary>The value of a slot. In a query with groups, it is one of the slots that make them.</summary>
/// <param name="Slot">The slot's number, from 0.</param>
public sealed record SlotOutput(int Slot) : Output;

/// <summary>The number of rows in a group, as a <see cref="long"/>.</summary>
public sealed record RowCountOutput : Output;

/// <summary>A calculation over one slot of all the rows in a group. Without any row, it is null.</summary>
/// <param name="Function">The calculation.</param>
/// <param name="Slot">The slot's number, from 0.</param>
/// <param name="IsDistinct">Whether equal values count once.</param>
public sealed record AggregateOutput(AggregateFunction Function, int Slot, bool IsDistinct) : Output
{
    /// <summary>
    /// Gets a value indicating whether a total or an average without any value is 0 instead of null. An inner query needs
    /// that, because the query around it compares what it returns.
    /// </summary>
    public bool IsZeroWhenEmpty { get; init; }
}

/// <summary>A calculation over many values.</summary>
public enum AggregateFunction
{
    /// <summary>How many values there are, as a <see cref="long"/>.</summary>
    Count,

    /// <summary>Their total. For whole numbers it is a whole number, even when it is larger than the column could hold.</summary>
    Sum,

    /// <summary>Their average. For whole numbers it keeps its fraction.</summary>
    Average,

    /// <summary>The smallest.</summary>
    Minimum,

    /// <summary>The largest.</summary>
    Maximum,
}

/// <summary>A comparison that must hold for a group.</summary>
/// <param name="Output">What the group gives.</param>
/// <param name="Operator">How they compare.</param>
/// <param name="Value">The value from the question. A provider must send it as a parameter.</param>
/// <param name="AreMoments">Whether both are dates with a time, even when the database keeps them as texts.</param>
public sealed record GroupCondition(Output Output, ComparisonOperator Operator, ValueOperand Value, bool AreMoments = false);

/// <summary>Something to sort by.</summary>
/// <param name="Output">What to sort by.</param>
/// <param name="IsDescending">Whether the largest comes first.</param>
public sealed record OutputOrder(Output Output, bool IsDescending);

/// <summary>Something that must hold for a row.</summary>
public abstract record Condition;

/// <summary>A column has a value.</summary>
/// <param name="Column">The column.</param>
public sealed record HasValue(ColumnReference Column) : Condition;

/// <summary>No rows of other tables fit. The conditions can use the tables around this one too.</summary>
/// <param name="Tables">The other tables. Where an alias is also used around this condition, it means the table here.</param>
/// <param name="Conditions">What makes them fit.</param>
public sealed record NoneExist(IReadOnlyList<TableUse> Tables, IReadOnlyList<Condition> Conditions) : Condition;

/// <summary>Two things compare as asked.</summary>
/// <param name="Left">The left side.</param>
/// <param name="Operator">How they compare.</param>
/// <param name="Right">The right side.</param>
/// <param name="AreMoments">Whether both are dates with a time, even when the database keeps them as texts.</param>
/// <param name="AreKeys">
/// Whether a column is compared with its text in an IRI. Then every letter counts, also what the database overlooks elsewhere:
/// 01 is not 1, and "A" is neither "a" nor "A ".
/// </param>
public sealed record Comparison(Operand Left, ComparisonOperator Operator, Operand Right, bool AreMoments = false, bool AreKeys = false) : Condition;

/// <summary>A text contains another one. Capitals and small letters differ, whatever the database does elsewhere.</summary>
/// <param name="Place">Where the other text must be.</param>
/// <param name="Whole">The text to look in.</param>
/// <param name="Part">The text to look for. An empty one is in every text.</param>
public sealed record TextMatch(TextPlace Place, Operand Whole, Operand Part) : Condition;

/// <summary>
/// A text is written as a number. Spaces, tabs and line breaks around it do not count. A whole number is an optional sign and
/// 1 to 18 digits. An exact number can also have a point and up to 10 digits after it. A database can take fewer digits, but
/// never another number. It holds or does not, also for a text that is no number.
/// </summary>
/// <param name="Text">The text, which is not NULL.</param>
/// <param name="Kind"><see cref="NumberKind.Whole"/> or <see cref="NumberKind.Exact"/>.</param>
public sealed record IsNumberText(Operand Text, NumberKind Kind) : Condition;

/// <summary>
/// A number has no fraction. A column of whole numbers can hold one with a fraction in some databases, such as SQLite.
/// </summary>
/// <param name="Number">The number, which is not NULL.</param>
public sealed record IsWholeNumber(Operand Number) : Condition;

/// <summary>All of these hold.</summary>
/// <param name="Conditions">The conditions. There is at least one.</param>
public sealed record AllOf(IReadOnlyList<Condition> Conditions) : Condition;

/// <summary>At least one of these holds.</summary>
/// <param name="Conditions">The conditions. There is at least one.</param>
public sealed record AnyOf(IReadOnlyList<Condition> Conditions) : Condition;

/// <summary>This does not hold. The columns in it have values, so it either holds or does not.</summary>
/// <param name="Condition">The condition.</param>
public sealed record Not(Condition Condition) : Condition;

/// <summary>A place in a text.</summary>
public enum TextPlace
{
    /// <summary>Anywhere.</summary>
    Anywhere,

    /// <summary>At the start.</summary>
    Start,

    /// <summary>At the end.</summary>
    End,
}

/// <summary>One side of a comparison.</summary>
public abstract record Operand;

/// <summary>A column's value.</summary>
/// <param name="Column">The column.</param>
public sealed record ColumnOperand(ColumnReference Column) : Operand;

/// <summary>A value from the question. A provider must send it as a parameter, never as part of the SQL text.</summary>
/// <param name="Value">A <see cref="string"/>, <see cref="long"/>, <see cref="decimal"/>, <see cref="double"/> or <see cref="bool"/>.</param>
public sealed record ValueOperand(object Value) : Operand;

/// <summary>A text in capitals, or in small letters.</summary>
/// <param name="Text">The text.</param>
/// <param name="IsUpper">Whether to use capitals.</param>
public sealed record LetterCaseOperand(Operand Text, bool IsUpper) : Operand;

/// <summary>Texts written one after another.</summary>
/// <param name="Parts">The texts. There is at least one.</param>
public sealed record JoinedTextOperand(IReadOnlyList<Operand> Parts) : Operand;

/// <summary>A part of a text. Places before the first character count, but hold nothing.</summary>
/// <param name="Text">The text.</param>
/// <param name="Start">The place of the first character to take, a whole number. The text starts at 1.</param>
/// <param name="Length">How many places to take, a whole number, or null for all that follow. Less than one takes nothing.</param>
public sealed record SubstringOperand(Operand Text, Operand Start, Operand? Length) : Operand;

/// <summary>
/// A text in which every place of another text is replaced, from the left and without overlap. Capitals and small letters
/// differ, whatever the database does elsewhere.
/// </summary>
/// <param name="Text">The text.</param>
/// <param name="Pattern">What to replace: a plain text, which is not empty.</param>
/// <param name="Replacement">What to put there. It can be empty.</param>
public sealed record ReplacedTextOperand(Operand Text, ValueOperand Pattern, ValueOperand Replacement) : Operand;

/// <summary>A number that the database works out.</summary>
/// <param name="Kind">The kind of the number.</param>
public abstract record NumberOperand(NumberKind Kind) : Operand;

/// <summary>A number from the question, in a place where other rows have a number that the database gives.</summary>
/// <param name="Value">The number.</param>
/// <param name="Kind">The kind to turn it into.</param>
public sealed record FixedNumberOperand(ValueOperand Value, NumberKind Kind) : NumberOperand(Kind);

/// <summary>How many characters a text has. One that takes two places in UTF-16 counts once.</summary>
/// <param name="Text">The text.</param>
public sealed record TextLengthOperand(Operand Text) : NumberOperand(NumberKind.Whole);

/// <summary>
/// The number that a text is written as, or NULL where <see cref="IsNumberText"/> does not hold. A provider that cannot do
/// this rightly refuses the query.
/// </summary>
/// <param name="Text">The text.</param>
/// <param name="Kind"><see cref="NumberKind.Whole"/> or <see cref="NumberKind.Exact"/>.</param>
public sealed record TextNumberOperand(Operand Text, NumberKind Kind) : NumberOperand(Kind);

/// <summary>A number without its sign.</summary>
/// <param name="Number">The number, which is first turned into the kind of the result.</param>
/// <param name="Kind">The kind of the result.</param>
public sealed record AbsoluteOperand(Operand Number, NumberKind Kind) : NumberOperand(Kind);

/// <summary>The nearest number without a fraction. Of two that are equally near it is the larger one, so -2.5 gives -2.</summary>
/// <param name="Number">The number, which is first turned into the kind of the result.</param>
/// <param name="Kind">The kind of the result.</param>
public sealed record RoundedOperand(Operand Number, NumberKind Kind) : NumberOperand(Kind);

/// <summary>The year, month or day of a date, with or without a time.</summary>
/// <param name="Date">The date.</param>
/// <param name="Part">Which part.</param>
public sealed record DatePartOperand(Operand Date, DatePart Part) : NumberOperand(NumberKind.Whole);

/// <summary>A part of a date.</summary>
public enum DatePart
{
    /// <summary>The year.</summary>
    Year,

    /// <summary>The month, from 1.</summary>
    Month,

    /// <summary>The day of the month, from 1.</summary>
    Day,
}

/// <summary>Two numbers added, subtracted, multiplied or divided. Dividing by zero gives NULL and no error.</summary>
/// <param name="Left">The left side.</param>
/// <param name="Operator">What to do with them.</param>
/// <param name="Right">The right side.</param>
/// <param name="Kind">The kind of the result. Both sides are first turned into it.</param>
public sealed record ArithmeticOperand(Operand Left, ArithmeticOperator Operator, Operand Right, NumberKind Kind) : NumberOperand(Kind);

/// <summary>What to do with two numbers.</summary>
public enum ArithmeticOperator
{
    /// <summary>Add them.</summary>
    Add,

    /// <summary>Take the right one from the left one.</summary>
    Subtract,

    /// <summary>Multiply them.</summary>
    Multiply,

    /// <summary>Divide the left one by the right one.</summary>
    Divide,
}

/// <summary>The kinds of numbers.</summary>
public enum NumberKind
{
    /// <summary>A whole number of 64 bits.</summary>
    Whole,

    /// <summary>An exact number with a fraction.</summary>
    Exact,

    /// <summary>A floating-point number of 64 bits.</summary>
    Real,
}

/// <summary>How two values compare.</summary>
public enum ComparisonOperator
{
    /// <summary>They are equal.</summary>
    Equal,

    /// <summary>They differ.</summary>
    NotEqual,

    /// <summary>The left one is less.</summary>
    Less,

    /// <summary>The left one is less, or they are equal.</summary>
    LessOrEqual,

    /// <summary>The left one is greater.</summary>
    Greater,

    /// <summary>The left one is greater, or they are equal.</summary>
    GreaterOrEqual,
}
