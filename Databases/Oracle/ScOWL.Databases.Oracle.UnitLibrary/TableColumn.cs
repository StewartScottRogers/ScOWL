using System.Globalization;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Oracle;

/// <summary>A column of a table.</summary>
/// <param name="Column">Its name, its table and its type as SQL writes it.</param>
/// <param name="Type">What sort of value it holds.</param>
/// <param name="NeedsNoSchema">Whether Oracle finds its table without the name of the schema.</param>
internal sealed record TableColumn(DatabaseColumn Column, ColumnType Type, bool NeedsNoSchema)
{
    /// <summary>Reads a row: schema, table, column, type, digits, digits after the point, letters, and 1 when it needs no schema.</summary>
    internal static TableColumn Read(IReadOnlyList<object?> row)
    {
        string dataType = (string)row[3]!;
        decimal? digits = (decimal?)row[4];
        decimal? scale = (decimal?)row[5];
        decimal letters = (decimal?)row[6] ?? 0;
        string name = dataType switch
        {
            "NUMBER" when digits is not null => string.Create(CultureInfo.InvariantCulture, $"NUMBER({digits:0},{scale ?? 0:0})"),
            _ when letters > 0 => string.Create(CultureInfo.InvariantCulture, $"{dataType}({letters:0})"),
            _ => dataType,
        };
        DatabaseColumn column = new(new TableName((string)row[0]!, (string)row[1]!), (string)row[2]!, name);
        return new TableColumn(column, ReadType(dataType, scale), (decimal)row[7]! != 0);
    }

    private static ColumnType ReadType(string dataType, decimal? scale) => dataType switch
    {
        "NUMBER" => scale is <= 0 ? ColumnType.WholeNumber : ColumnType.ExactNumber,
        "FLOAT" or "BINARY_FLOAT" or "BINARY_DOUBLE" => ColumnType.RealNumber,
        "VARCHAR2" or "NVARCHAR2" => ColumnType.Text,
        "CHAR" or "NCHAR" => ColumnType.PaddedText,
        "CLOB" or "NCLOB" => ColumnType.LongText,
        "BOOLEAN" => ColumnType.Truth,
        "DATE" => ColumnType.Day,
        _ when dataType.StartsWith("TIMESTAMP", StringComparison.Ordinal) =>
            dataType.EndsWith("TIME ZONE", StringComparison.Ordinal) ? ColumnType.MomentWithOffset : ColumnType.Moment,
        _ => ColumnType.Other,
    };
}
