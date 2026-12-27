namespace ScOWL.Databases.Abstractions;

/// <summary>
/// A question in the terms of tables, which belongs to no one database. Its blocks are alternatives: the answer is every
/// different row that any of them gives. Each row has the same slots, and the projection picks the ones to return.
/// </summary>
/// <param name="Blocks">The alternatives. There is at least one.</param>
/// <param name="Projection">The slots to return, in order. There is at least one.</param>
/// <param name="IsDistinct">Whether rows that are equal after the projection are returned once.</param>
/// <param name="Order">The slots to sort by, the most important first.</param>
/// <param name="Offset">How many rows to skip.</param>
/// <param name="Limit">The most rows to return, or null for all of them.</param>
public sealed record RelationalQuery(
    IReadOnlyList<SelectBlock> Blocks,
    IReadOnlyList<int> Projection,
    bool IsDistinct,
    IReadOnlyList<SlotOrder> Order,
    long Offset,
    long? Limit);

/// <summary>One alternative: tables joined by conditions that must all hold.</summary>
/// <param name="Tables">The tables.</param>
/// <param name="Conditions">The conditions.</param>
/// <param name="Slots">What goes into each slot.</param>
public sealed record SelectBlock(IReadOnlyList<TableUse> Tables, IReadOnlyList<Condition> Conditions, IReadOnlyList<Slot> Slots);

/// <summary>A table in a block. The same table can be there more than once.</summary>
/// <param name="Table">The table.</param>
/// <param name="Alias">Its name in this block: letters and digits only.</param>
public sealed record TableUse(TableName Table, string Alias);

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

/// <summary>A slot to sort by.</summary>
/// <param name="Slot">The slot's number, from 0.</param>
/// <param name="IsDescending">Whether the largest comes first.</param>
public sealed record SlotOrder(int Slot, bool IsDescending);

/// <summary>Something that must hold for a row.</summary>
public abstract record Condition;

/// <summary>A column has a value.</summary>
/// <param name="Column">The column.</param>
public sealed record HasValue(ColumnReference Column) : Condition;

/// <summary>Two things compare as asked.</summary>
/// <param name="Left">The left side.</param>
/// <param name="Operator">How they compare.</param>
/// <param name="Right">The right side.</param>
public sealed record Comparison(Operand Left, ComparisonOperator Operator, Operand Right) : Condition;

/// <summary>One side of a comparison.</summary>
public abstract record Operand;

/// <summary>A column's value.</summary>
/// <param name="Column">The column.</param>
public sealed record ColumnOperand(ColumnReference Column) : Operand;

/// <summary>A value from the question. A provider must send it as a parameter, never as part of the SQL text.</summary>
/// <param name="Value">A <see cref="string"/>, <see cref="long"/>, <see cref="decimal"/>, <see cref="double"/> or <see cref="bool"/>.</param>
public sealed record ValueOperand(object Value) : Operand;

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
