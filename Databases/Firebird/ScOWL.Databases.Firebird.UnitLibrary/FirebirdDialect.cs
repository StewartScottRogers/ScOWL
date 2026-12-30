using System.Globalization;
using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.Firebird;

/// <summary>What Firebird writes in its own way.</summary>
internal sealed class FirebirdDialect(ColumnTypes types) : SqlDialect
{
    /// <summary>The most bytes of a text in an answer.</summary>
    internal const int LongestAnswer = 32_765;

    // The most characters of a text that is not a BLOB. Each can take four bytes.
    private const int LongestText = 8_191;
    private const int BytesInACharacter = 4;
    private const string Exact = "DECFLOAT(34)";

    protected override string OneRow => " FROM RDB$DATABASE";

    public override string QuoteIdentifier(string identifier) =>
        $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    // Without a type, Firebird takes the type of what is beside it, and there is not always one.
    public override string WriteParameter(int number, object value) => value switch
    {
        long => "CAST(? AS BIGINT)",
        decimal => $"CAST(? AS {Exact})",
        double => "CAST(? AS DOUBLE PRECISION)",
        bool => "CAST(? AS BOOLEAN)",
        _ => $"CAST(? AS VARCHAR({LongestText}) CHARACTER SET UTF8)",
    };

    // To Firebird, two equal BLOBs are two values, and "a" is the same as "a ". As bytes, equal texts are equal and others are not.
    public override string WriteColumnSlot(string sql, TableName table, string column)
    {
        int length = types.FindLength(table, column);
        return types.Find(table, column) switch
        {
            ColumnType.Text when length is > 0 and <= LongestText =>
                $"CAST(CAST({sql} AS VARCHAR({length}) CHARACTER SET UTF8) AS VARCHAR({Math.Min(length * BytesInACharacter, LongestAnswer)}) CHARACTER SET OCTETS)",
            ColumnType.Text => WriteTextSlot(WriteText(sql)),
            ColumnType.LongBytes => WriteTextSlot(sql),
            _ => sql,
        };
    }

    // Firebird allows 256 tables in a question, and one that is only there for its type counts too.
    public override string WriteEmptyColumn(string table, string column) => $"CAST(NULL AS TYPE OF COLUMN {table}.{column})";

    public override string WriteTextSlot(string text) => $"CAST({text} AS VARCHAR({LongestAnswer}) CHARACTER SET OCTETS)";

    public override string WriteText(string sql) => $"CAST({sql} AS BLOB SUB_TYPE TEXT CHARACTER SET UTF8)";

    public override string WriteNumber(string sql, NumberKind kind) => kind switch
    {
        NumberKind.Whole => $"CAST({sql} AS BIGINT)",
        NumberKind.Exact => $"CAST({sql} AS {Exact})",
        NumberKind.Real => $"CAST({sql} AS DOUBLE PRECISION)",
        _ => throw new NotSupportedException($"Unknown kind of number {kind}."),
    };

    // Firebird stops with an error when a text beside a number or a date is none. But an ontology can link a key that is a
    // number in one table to one that is a text in another, and an IRI can end in anything. Only equality can be decided from
    // the texts: as a text, 10 comes before 9.
    public override (string Left, string Right) WriteSides(ComparedSide left, ComparisonOperator comparison, ComparedSide right)
    {
        bool isEquality = comparison is ComparisonOperator.Equal or ComparisonOperator.NotEqual;
        return isEquality && MustBeTexts(left, right)
            ? (WriteText(left.Sql), WriteText(right.Sql))
            : (WriteSide(left, right), WriteSide(right, left));
    }

    public override string WriteTextLength(string text) => $"CHAR_LENGTH({text})";

    // Firebird takes only places of 32 bits, and no text is that long.
    protected override string WriteTextPart(string text, string start, string? length) => length is null
        ? $"SUBSTRING({text} FROM {WriteSmall(start)})"
        : $"SUBSTRING({text} FROM {WriteSmall(start)} FOR {WriteSmall(length)})";

    public override string WriteDatePart(string date, DatePart part) => $"EXTRACT({part.ToString().ToUpperInvariant()} FROM CAST({date} AS TIMESTAMP))";

    public override string WriteTextMatch(TextPlace place, Func<string> writeWhole, Func<string> writePart) => place switch
    {
        TextPlace.Anywhere => $"POSITION({writePart()} IN {writeWhole()}) > 0",
        TextPlace.Start => $"{writeWhole()} STARTING WITH {writePart()}",
        TextPlace.End => $"REVERSE({writeWhole()}) STARTING WITH REVERSE({writePart()})",
        _ => throw new NotSupportedException($"Unknown place {place}."),
    };

    // To Firebird, NULL comes first in both directions unless it is told otherwise.
    public override string WriteDirection(bool isDescending) => isDescending ? " DESC NULLS LAST" : " NULLS FIRST";

    public override string WriteRowCount() => "COUNT(*)";

    // The average of whole numbers would be a whole number.
    public override string WriteAggregate(AggregateFunction function, string column, bool isDistinct)
    {
        string distinct = isDistinct ? "DISTINCT " : string.Empty;
        return function switch
        {
            AggregateFunction.Count => $"COUNT({distinct}{column})",
            AggregateFunction.Sum => $"SUM({distinct}{column})",
            AggregateFunction.Average => $"AVG({distinct}CAST({column} AS {Exact}))",
            AggregateFunction.Minimum => $"MIN({column})",
            AggregateFunction.Maximum => $"MAX({column})",
            _ => throw new NotSupportedException($"Unknown calculation {function}."),
        };
    }

    public override string WritePaging(long offset, long? limit) => limit is null ? $"OFFSET {offset} ROWS" : $"OFFSET {offset} ROWS FETCH NEXT {limit} ROWS ONLY";

    private static string WriteSmall(string number) => $"CAST(MINVALUE({number}, {int.MaxValue}) AS INTEGER)";

    private bool MustBeTexts(ComparedSide left, ComparedSide right)
    {
        ColumnType leftType = FindType(left);
        ColumnType rightType = FindType(right);
        return IsTextBeside(left, leftType, rightType) || IsTextBeside(right, rightType, leftType);
    }

    private ColumnType FindType(ComparedSide side) => side switch
    {
        { Column: (TableName table, string column) } => types.Find(table, column),
        { Value: long } => ColumnType.WholeNumber,
        { Value: decimal } => ColumnType.ExactNumber,
        { Value: double } => ColumnType.RealNumber,
        { Value: bool } => ColumnType.Truth,
        _ => ColumnType.Other,
    };

    // A text that can be a value of the column beside it is one. The 7 in an IRI is, beside a column of numbers.
    private static bool IsTextBeside(ComparedSide side, ColumnType type, ColumnType otherType) => (side.Value, otherType) switch
    {
        (string text, ColumnType.WholeNumber) => !IsWholeNumber(text),
        (string text, ColumnType.ExactNumber or ColumnType.RealNumber) => !IsNumber(text),
        (string text, ColumnType.Moment) => !IsMoment(text),
        (string, ColumnType.Truth or ColumnType.Other) => true,
        _ => type == ColumnType.Text && otherType is ColumnType.WholeNumber or ColumnType.ExactNumber or ColumnType.RealNumber or ColumnType.Moment or ColumnType.Truth,
    };

    private string WriteSide(ComparedSide side, ComparedSide other) => (side.Value, FindType(other)) switch
    {
        (string, ColumnType.WholeNumber) => $"CAST({side.Sql} AS BIGINT)",
        (string, ColumnType.ExactNumber) => $"CAST({side.Sql} AS {Exact})",
        (string or decimal, ColumnType.RealNumber) => $"CAST({side.Sql} AS DOUBLE PRECISION)",
        (string text, ColumnType.Moment) => WriteMoment(side.Sql, text),
        _ => side.Sql,
    };

    // Firebird knows neither the T between a date and its time nor the Z for UTC. The connection's own time zone is UTC.
    private static string WriteMoment(string sql, string text)
    {
        string spaced = $"REPLACE({sql}, 'T', ' ')";
        return HasOffset(text)
            ? $"CAST(CAST(REPLACE({spaced}, 'Z', '+00:00') AS TIMESTAMP WITH TIME ZONE) AT TIME ZONE 'UTC' AS TIMESTAMP)"
            : $"CAST({spaced} AS TIMESTAMP)";
    }

    // Before the T, a minus sign only divides the date.
    private static bool HasOffset(string text)
    {
        int time = text.IndexOf('T', StringComparison.Ordinal);
        return time >= 0 && text.AsSpan(time).IndexOfAny('Z', '+', '-') >= 0;
    }

    // Firebird keeps four digits of a second. No value of it equals a text with more.
    private static bool IsMoment(string text) =>
        DateTimeOffset.TryParseExact(text, ["yyyy-MM-dd", "yyyy-MM-ddTHH:mm:ss.FFFFK"], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _);

    private static bool IsNumber(string text) => decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _);

    // "01" is not how 1 is written, so an IRI that ends in 01 is not the IRI of number 1.
    private static bool IsWholeNumber(string text) =>
        long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long number)
        && number.ToString(CultureInfo.InvariantCulture) == text;
}
