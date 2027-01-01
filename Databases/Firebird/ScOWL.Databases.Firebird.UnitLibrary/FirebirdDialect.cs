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

    // More characters than any date with a time and an offset has.
    private const int LongestMoment = 60;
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
        if ((left.IsMoment || right.IsMoment) && (FindType(left) == ColumnType.Text || FindType(right) == ColumnType.Text))
        {
            return (WriteAsMoment(left), WriteAsMoment(right));
        }

        bool isEquality = comparison is ComparisonOperator.Equal or ComparisonOperator.NotEqual;
        return isEquality && MustBeTexts(left, right)
            ? (WriteText(left.Sql), WriteText(right.Sql))
            : (WriteSide(left, right), WriteSide(right, left));
    }

    // To Firebird, "a" is the same as "a ".
    public override KeyMatch MatchKey(TableName table, string column, string text) => types.Find(table, column) switch
    {
        ColumnType.Text => KeyMatch.ByLetter,
        ColumnType.WholeNumber when !KeyText.IsWholeNumber(text) => KeyMatch.Never,
        ColumnType.ExactNumber or ColumnType.RealNumber when !KeyText.IsNumber(text) => KeyMatch.Never,
        _ => KeyMatch.ByValue,
    };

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
        (string text, ColumnType.WholeNumber) => !KeyText.IsWholeNumber(text),
        (string text, ColumnType.ExactNumber or ColumnType.RealNumber) => !decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _),
        (string text, ColumnType.Moment) => !IsMoment(text),
        (string, ColumnType.Truth or ColumnType.Other) => true,
        _ => type == ColumnType.Text && otherType is ColumnType.WholeNumber or ColumnType.ExactNumber or ColumnType.RealNumber or ColumnType.Moment or ColumnType.Truth,
    };

    private string WriteSide(ComparedSide side, ComparedSide other) => (side.Value, FindType(other)) switch
    {
        (string, ColumnType.WholeNumber) => $"CAST({side.Sql} AS BIGINT)",

        // Beside a DECIMAL column, Firebird gives a whole number the digits that the column has after the point, and stops
        // when 64 bits do not hold them all. CEIL, FLOOR and xsd:integer compare with the largest whole number there is.
        (string or long, ColumnType.ExactNumber) => $"CAST({side.Sql} AS {Exact})",
        (string or decimal, ColumnType.RealNumber) => $"CAST({side.Sql} AS DOUBLE PRECISION)",
        (string text, ColumnType.Moment) => WriteMoment(side.Sql, text),
        _ => side.Sql,
    };

    private string WriteAsMoment(ComparedSide side) => (side.Value, FindType(side)) switch
    {
        (string text, _) when !DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _) => $"CAST(CASE WHEN 1 = 0 THEN {side.Sql} END AS TIMESTAMP)",
        (string text, _) => WriteMoment(side.Sql, text),
        (_, ColumnType.Text) => WriteStoredMoment(side.IsOutput ? $"CAST({side.Sql} AS VARCHAR({LongestText}) CHARACTER SET UTF8)" : side.Sql),
        _ => side.Sql,
    };

    // Firebird stops with an error at a text that is no time, so only a text that looks like one gets that far.
    private static string WriteStoredMoment(string sql)
    {
        const string Pattern = @"[0-9]{4}\-[0-9]{2}\-[0-9]{2}[T ][0-9]{2}:[0-9]{2}:[0-9]{2}(.[0-9]+)?";
        const string OffsetPattern = @"(Z|[\+\-][0-9]{2}:[0-9]{2})";
        string text = $"TRIM(SUBSTRING({sql} FROM 1 FOR {LongestMoment}))";
        return $"""
            CASE WHEN {text} SIMILAR TO '{Pattern}' ESCAPE '\' THEN {WriteMoment(text, hasOffset: false)}
            WHEN {text} SIMILAR TO '{Pattern}{OffsetPattern}' ESCAPE '\' THEN {WriteMoment(text, hasOffset: true)} END
            """;
    }

    // Firebird knows neither the T between a date and its time nor the Z for UTC. The connection's own time zone is UTC.
    private static string WriteMoment(string sql, string text) => WriteMoment(sql, HasOffset(text));

    private static string WriteMoment(string sql, bool hasOffset)
    {
        string spaced = $"REPLACE({sql}, 'T', ' ')";
        return hasOffset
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
}
