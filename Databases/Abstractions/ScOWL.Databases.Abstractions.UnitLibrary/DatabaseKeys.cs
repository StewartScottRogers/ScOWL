namespace ScOWL.Databases.Abstractions;

/// <summary>How the tables of a database say which row is which, and which rows belong together.</summary>
/// <param name="PrimaryKeys">The primary keys. A table without one is not among them.</param>
/// <param name="ForeignKeys">The links from one table to another, or to itself.</param>
public sealed record DatabaseKeys(IReadOnlyList<PrimaryKey> PrimaryKeys, IReadOnlyList<ForeignKey> ForeignKeys);

/// <summary>The columns whose values together tell a row from every other row of its table.</summary>
/// <param name="Table">The table.</param>
/// <param name="Columns">The columns, in the order of the key.</param>
public sealed record PrimaryKey(TableName Table, IReadOnlyList<string> Columns);

/// <summary>Columns whose values name a row of another table.</summary>
/// <param name="Table">The table that has the columns.</param>
/// <param name="Columns">The columns.</param>
/// <param name="Parent">The table that they point to.</param>
/// <param name="ParentColumns">The column of that table for each of the columns, in the same order.</param>
public sealed record ForeignKey(TableName Table, IReadOnlyList<string> Columns, TableName Parent, IReadOnlyList<string> ParentColumns);
