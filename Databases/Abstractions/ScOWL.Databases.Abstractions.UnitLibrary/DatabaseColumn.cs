namespace ScOWL.Databases.Abstractions;

/// <summary>A column that a database has.</summary>
/// <param name="Table">Its table or view, always with its schema when the database has schemas.</param>
/// <param name="Name">Its name.</param>
/// <param name="DataType">Its type, in the database's own words.</param>
public sealed record DatabaseColumn(TableName Table, string Name, string DataType);
