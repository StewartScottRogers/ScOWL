using System.Globalization;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Firebird;

/// <summary>A column of a table.</summary>
/// <param name="Column">Its name, its table and its type as SQL writes it.</param>
/// <param name="Type">What sort of value it holds.</param>
/// <param name="Length">For a text with a longest length, how many characters that is. Otherwise 0.</param>
internal sealed record TableColumn(DatabaseColumn Column, ColumnType Type, int Length)
{
    private const int Bytes = 1;

    /// <summary>Reads a row of Firebird's own tables: table, column, type, sub-type, scale, digits, length and character set.</summary>
    internal static TableColumn Read(object?[] row)
    {
        int[] facts = [.. row.Skip(2).Select(value => (int)(long)(value ?? 0L))];
        (int type, int subType, int scale, int digits, int length, int letterSet) = (facts[0], facts[1], -facts[2], facts[3], facts[4], facts[5]);
        string size = length.ToString(CultureInfo.InvariantCulture);
        string exact = $"NUMERIC({digits.ToString(CultureInfo.InvariantCulture)},{scale.ToString(CultureInfo.InvariantCulture)})";
        (string name, ColumnType sort) = type switch
        {
            7 or 8 or 16 or 26 when scale > 0 || subType > 0 => (exact, scale > 0 ? ColumnType.ExactNumber : ColumnType.WholeNumber),
            7 => ("SMALLINT", ColumnType.WholeNumber),
            8 => ("INTEGER", ColumnType.WholeNumber),
            16 => ("BIGINT", ColumnType.WholeNumber),
            26 => ("INT128", ColumnType.WholeNumber),
            24 => ("DECFLOAT(16)", ColumnType.ExactNumber),
            25 => ("DECFLOAT(34)", ColumnType.ExactNumber),
            10 => ("FLOAT", ColumnType.RealNumber),
            27 => ("DOUBLE PRECISION", ColumnType.RealNumber),
            12 => ("DATE", ColumnType.Moment),
            35 => ("TIMESTAMP", ColumnType.Moment),
            29 => ("TIMESTAMP WITH TIME ZONE", ColumnType.Moment),
            13 => ("TIME", ColumnType.Other),
            28 => ("TIME WITH TIME ZONE", ColumnType.Other),
            23 => ("BOOLEAN", ColumnType.Truth),
            14 when letterSet == Bytes => ($"BINARY({size})", ColumnType.LongBytes),
            37 when letterSet == Bytes => ($"VARBINARY({size})", ColumnType.LongBytes),
            14 => ($"CHAR({size})", ColumnType.Text),
            37 => ($"VARCHAR({size})", ColumnType.Text),
            261 when subType == 1 => ("BLOB SUB_TYPE TEXT", ColumnType.Text),
            261 => ("BLOB", ColumnType.LongBytes),
            _ => ("UNKNOWN", ColumnType.Other),
        };
        return new TableColumn(new DatabaseColumn(new TableName(null, (string)row[0]!), (string)row[1]!, name), sort, length);
    }
}
