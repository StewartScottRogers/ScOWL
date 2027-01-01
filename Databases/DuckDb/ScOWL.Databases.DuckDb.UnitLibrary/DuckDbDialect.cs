using System.Globalization;
using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.DuckDb;

/// <summary>What DuckDB writes in its own way.</summary>
internal sealed class DuckDbDialect(ColumnTypes types) : SqlDialect
{
    public override string QuoteIdentifier(string identifier) =>
        $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    // A number keeps its own type. 1.5 is a fair question about a column of whole numbers.
    public override string WriteParameter(int number, object value)
    {
        string place = $"${number.ToString(CultureInfo.InvariantCulture)}";
        return value switch
        {
            long => $"CAST({place} AS BIGINT)",
            double => $"CAST({place} AS DOUBLE)",
            bool => $"CAST({place} AS BOOLEAN)",
            decimal exact => $"CAST({place} AS {WriteTypeOf(exact)})",
            _ => place,
        };
    }

    // DuckDB stops with an error when a text beside a number is none. But an ontology can link a key that is a number in one
    // table to one that is a text in another, and an IRI can end in anything. Only equality can be decided from the texts: as
    // a text, 10 comes before 9.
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

    public override string WriteText(string sql) => $"CAST({sql} AS VARCHAR)";

    public override KeyMatch MatchKey(TableName table, string column, string text) => types.Find(table, column) switch
    {
        ColumnType.WholeNumber when !KeyText.IsWholeNumber(text) => KeyMatch.Never,
        ColumnType.ExactNumber or ColumnType.RealNumber when !KeyText.IsNumber(text) => KeyMatch.Never,
        _ => KeyMatch.ByValue,
    };

    public override string WriteRowCount() => "COUNT(*)";

    public override string WriteAggregate(AggregateFunction function, string column, bool isDistinct)
    {
        string distinct = isDistinct ? "DISTINCT " : string.Empty;
        return function switch
        {
            AggregateFunction.Count => $"COUNT({distinct}{column})",
            AggregateFunction.Sum => $"SUM({distinct}{column})",
            AggregateFunction.Average => $"AVG({distinct}{column})",
            AggregateFunction.Minimum => $"MIN({column})",
            AggregateFunction.Maximum => $"MAX({column})",
            _ => throw new NotSupportedException($"Unknown calculation {function}."),
        };
    }

    // A decimal type in a CAST needs a fixed number of digits, which could cut some off. Multiplying by 1 keeps them all.
    public override string WriteNumber(string sql, NumberKind kind) => kind switch
    {
        NumberKind.Whole => $"CAST({sql} AS BIGINT)",
        NumberKind.Exact => $"({sql} * CAST(1 AS DECIMAL(1, 0)))",
        NumberKind.Real => $"CAST({sql} AS DOUBLE)",
        _ => throw new NotSupportedException($"Unknown kind of number {kind}."),
    };

    // DuckDB refuses places of more than 32 bits, and no text is that long.
    protected override string WriteTextPart(string text, string start, string? length) =>
        base.WriteTextPart(text, WriteSmall(start), length is null ? null : WriteSmall(length));

    public override string WriteDatePart(string date, DatePart part) => $"EXTRACT({part.ToString().ToUpperInvariant()} FROM CAST({date} AS TIMESTAMP))";

    public override string WriteTextMatch(TextPlace place, Func<string> writeWhole, Func<string> writePart) => place switch
    {
        TextPlace.Anywhere => $"contains({writeWhole()}, {writePart()})",
        TextPlace.Start => $"starts_with({writeWhole()}, {writePart()})",
        TextPlace.End => $"ends_with({writeWhole()}, {writePart()})",
        _ => throw new NotSupportedException($"Unknown place {place}."),
    };

    public override string WriteIsNumberText(Func<string> writeText, NumberKind kind)
    {
        string pattern = kind == NumberKind.Whole ? @"[+-]?[0-9]{1,18}" : @"[+-]?([0-9]{1,18}(\.[0-9]{0,10})?|\.[0-9]{1,10})";
        return $"regexp_full_match({WriteTrimmed(writeText())}, '{pattern}')";
    }

    public override string WriteTextNumber(Func<string> writeText, NumberKind kind) =>
        $"TRY_CAST({WriteTrimmed(writeText())} AS {(kind == NumberKind.Whole ? "BIGINT" : "DECIMAL(28, 10)")})";

    private static string WriteTrimmed(string text) => $"trim({text}, ' ' || chr(9) || chr(10) || chr(13))";

    // To DuckDB, NULL comes last in both directions unless it is told otherwise.
    public override string WriteDirection(bool isDescending) => isDescending ? " DESC NULLS LAST" : " NULLS FIRST";

    public override string WritePaging(long offset, long? limit) => limit is null ? $"OFFSET {offset}" : $"LIMIT {limit} OFFSET {offset}";

    private static string WriteSmall(string number) => $"LEAST({number}, {int.MaxValue})";

    private static string WriteTypeOf(decimal exact)
    {
        string digits = Math.Abs(exact).ToString(CultureInfo.InvariantCulture);
        int length = digits.Count(char.IsAsciiDigit);
        return $"DECIMAL({length}, {exact.Scale})";
    }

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
        _ => ColumnType.Other,
    };

    // A text that can be a value of the column beside it is one. The 7 in an IRI is, beside a column of numbers.
    private static bool IsTextBeside(ComparedSide side, ColumnType type, ColumnType otherType) => (side.Value, otherType) switch
    {
        (string text, ColumnType.WholeNumber) => !KeyText.IsWholeNumber(text),
        (string text, ColumnType.ExactNumber or ColumnType.RealNumber) => !decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _),
        (string, ColumnType.Other) => true,
        _ => type == ColumnType.Text && otherType is ColumnType.WholeNumber or ColumnType.ExactNumber or ColumnType.RealNumber,
    };

    // Beside a time without an offset, DuckDB skips the offset of a text. TRY_CAST makes a text that is no time equal to none.
    private string WriteSide(ComparedSide side, ComparedSide other) => (side.Value, FindType(other)) switch
    {
        (string, ColumnType.WholeNumber) => $"CAST({side.Sql} AS BIGINT)",
        (string text, ColumnType.ExactNumber or ColumnType.RealNumber) when decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal exact) => $"CAST({side.Sql} AS {WriteTypeOf(exact)})",
        (string text, ColumnType.Moment) => HasOffset(text) ? $"(TRY_CAST({side.Sql} AS TIMESTAMP WITH TIME ZONE) AT TIME ZONE 'UTC')" : $"TRY_CAST({side.Sql} AS TIMESTAMP)",
        (string text, ColumnType.MomentInUtc) => WriteMomentInUtc(side.Sql, HasOffset(text)),
        _ => side.Sql,
    };

    private string WriteAsMoment(ComparedSide side) => (side.Value, FindType(side)) switch
    {
        (string text, _) => WriteMomentInUtc(side.Sql, HasOffset(text)),
        (_, ColumnType.Text) => $$"""
            CASE WHEN NOT regexp_matches({{side.Sql}}, '^\d{4}-\d\d-\d\d[T ]\d\d:\d\d:\d\d') THEN NULL
            WHEN regexp_matches({{side.Sql}}, '(Z|[+-]\d\d:\d\d)$') THEN {{WriteMomentInUtc(side.Sql, hasOffset: true)}}
            ELSE {{WriteMomentInUtc(side.Sql, hasOffset: false)}} END
            """,
        (_, ColumnType.Moment) => $"({side.Sql} AT TIME ZONE 'UTC')",
        _ => side.Sql,
    };

    private static string WriteMomentInUtc(string sql, bool hasOffset) =>
        hasOffset ? $"TRY_CAST({sql} AS TIMESTAMP WITH TIME ZONE)" : $"(TRY_CAST({sql} AS TIMESTAMP) AT TIME ZONE 'UTC')";

    // Before the T, a minus sign only divides the date.
    private static bool HasOffset(string text)
    {
        int time = text.IndexOf('T', StringComparison.Ordinal);
        return time >= 0 && text.AsSpan(time).IndexOfAny('Z', '+', '-') >= 0;
    }
}
