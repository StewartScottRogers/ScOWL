using System.Globalization;
using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.MySql;

/// <summary>What MySQL writes in its own way.</summary>
internal class MySqlDialect(ColumnTypes types) : SqlDialect
{
    public override string QuoteIdentifier(string identifier) =>
        $"`{identifier.Replace("`", "``", StringComparison.Ordinal)}`";

    // To compare a text with a number, MySQL reads a number from its start. So 'x' would equal 0, and '7b' would equal 7.
    // Only equality can be decided from the texts: as a text, 10 comes before 9.
    public override (string Left, string Right) WriteSides(ComparedSide left, ComparisonOperator comparison, ComparedSide right)
    {
        if ((left.IsMoment || right.IsMoment) && (IsTextColumn(left) || IsTextColumn(right)))
        {
            return (WriteAsMoment(left), WriteAsMoment(right));
        }

        ColumnType leftType = FindType(left, right);
        ColumnType rightType = FindType(right, left);
        bool isEquality = comparison is ComparisonOperator.Equal or ComparisonOperator.NotEqual;
        return isEquality && (IsTextBesideNumber(leftType, rightType) || IsTextBesideNumber(rightType, leftType))
            ? (WriteText(left.Sql), WriteText(right.Sql))
            : (WriteSide(left, leftType), WriteSide(right, rightType));
    }

    // Most of its collations take capitals for small letters, and many skip spaces at the end.
    public override KeyMatch MatchKey(TableName table, string column, string text) => types.Find(table, column) switch
    {
        ColumnType.Text => KeyMatch.ByLetter,
        ColumnType.WholeNumber when !KeyText.IsWholeNumber(text) => KeyMatch.Never,
        ColumnType.Number when !KeyText.IsNumber(text) => KeyMatch.Never,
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
        NumberKind.Whole => $"CAST({sql} AS SIGNED)",
        NumberKind.Exact => $"({sql} * CAST(1 AS DECIMAL(1, 0)))",
        NumberKind.Real => $"CAST({sql} AS DOUBLE)",
        _ => throw new NotSupportedException($"Unknown kind of number {kind}."),
    };

    // Two columns can have different collations, which MySQL refuses to mix, so every text gets the connection's own.
    public override string WriteText(string sql) => $"CAST({sql} AS CHAR)";

    // To MySQL, || means OR.
    public override string WriteJoinedText(IReadOnlyList<string> texts) => $"CONCAT({string.Join(", ", texts)})";

    public override string WriteTextLength(string text) => $"CHAR_LENGTH({text})";

    public override string WriteDatePart(string date, DatePart part) => $"EXTRACT({part.ToString().ToUpperInvariant()} FROM {date})";

    // As bytes, every letter differs from every other, and so does a space at the end.
    public override string WriteTextMatch(TextPlace place, Func<string> writeWhole, Func<string> writePart) => place switch
    {
        TextPlace.Anywhere => $"INSTR({WriteBytes(writeWhole())}, {WriteBytes(writePart())}) > 0",
        TextPlace.Start => $"INSTR({WriteBytes(writeWhole())}, {WriteBytes(writePart())}) = 1",
        TextPlace.End => $"RIGHT({WriteBytes(writeWhole())}, LENGTH({writePart()})) = {WriteBytes(writePart())}",
        _ => throw new NotSupportedException($"Unknown place {place}."),
    };

    // In a text of MySQL, a backslash before a point is lost, so the point stands in brackets.
    public override string WriteIsNumberText(Func<string> writeText, NumberKind kind)
    {
        string pattern = kind == NumberKind.Whole ? "^[+-]?[0-9]{1,18}$" : "^[+-]?([0-9]{1,18}([.][0-9]{0,10})?|[.][0-9]{1,10})$";

        // Here, $ also stands before a line break at the end, of any kind, so no other sign may be there at all.
        return $"({WriteTrimmed(writeText())} REGEXP '{pattern}' AND {WriteTrimmed(writeText())} NOT REGEXP '[^0-9+.-]')";
    }

    public override string WriteTextNumber(Func<string> writeText, NumberKind kind) =>
        $"CAST({WriteTrimmed(writeText())} AS {(kind == NumberKind.Whole ? "SIGNED" : "DECIMAL(28, 10)")})";

    private static string WriteTrimmed(string text) => $"REGEXP_REPLACE({text}, '^[ \\t\\r\\n]+|[ \\t\\r\\n]+$', '')";

    // MySQL cannot skip rows without a limit, and its manual says to use this one.
    public override string WritePaging(long offset, long? limit) =>
        $"LIMIT {limit?.ToString(CultureInfo.InvariantCulture) ?? "18446744073709551615"} OFFSET {offset}";

    private static string WriteBytes(string text) => $"CAST({text} AS BINARY)";

    private ColumnType FindType(ComparedSide side, ComparedSide other) => side switch
    {
        { Column: (TableName table, string column) } => types.Find(table, column),
        { Value: long } => ColumnType.WholeNumber,
        { Value: decimal or double } => ColumnType.Number,
        { Value: string text } when other.Column is (TableName table, string column) => FindTypeBeside(text, types.Find(table, column)),
        _ => ColumnType.Other,
    };

    // A text that can be a value of the column beside it is one. The 7 in an IRI is, beside a column of numbers.
    private static ColumnType FindTypeBeside(string text, ColumnType columnType) => columnType switch
    {
        ColumnType.WholeNumber when !KeyText.IsWholeNumber(text) => ColumnType.Text,
        ColumnType.Number when !decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _) => ColumnType.Text,
        _ => columnType,
    };

    private static bool IsTextBesideNumber(ColumnType one, ColumnType other) =>
        one == ColumnType.Text && other is (ColumnType.WholeNumber or ColumnType.Number);

    private string WriteSide(ComparedSide side, ColumnType type) => (side.Value, type) switch
    {
        // As they are, MySQL would compare the text and the column as numbers of 53 bits.
        (string, ColumnType.WholeNumber) => WriteNumber(side.Sql, NumberKind.Whole),
        (string, ColumnType.Number) => WriteNumber(side.Sql, NumberKind.Exact),

        (string text, ColumnType.Moment) => WriteMoment(side.Sql, text),
        _ => side.Sql,
    };

    private bool IsTextColumn(ComparedSide side) => side.Column is (TableName table, string column) && types.Find(table, column) == ColumnType.Text;

    private string WriteAsMoment(ComparedSide side) => side.Value switch
    {
        string text => $"CAST({WriteMoment(side.Sql, text)} AS DATETIME(6))",
        _ when IsTextColumn(side) => WriteStoredMoment(side.Sql),
        _ => side.Sql,
    };

    // A cast makes a text that is no time NULL, but it also takes other texts for one, and MariaDB skips an offset.
    private static string WriteStoredMoment(string text) => $$"""
        CASE WHEN {{text}} NOT REGEXP '^[0-9]{4}-[0-9]{2}-[0-9]{2}[T ][0-9]{2}:[0-9]{2}:[0-9]{2}' THEN NULL
        WHEN {{text}} LIKE '%Z' THEN CAST(LEFT({{text}}, CHAR_LENGTH({{text}}) - 1) AS DATETIME(6))
        WHEN {{text}} REGEXP '[+-][0-9]{2}:[0-9]{2}$' THEN CAST(LEFT({{text}}, CHAR_LENGTH({{text}}) - 6) AS DATETIME(6))
            - INTERVAL CONCAT(LEFT(RIGHT({{text}}, 6), 1), '1') * (LEFT(RIGHT({{text}}, 5), 2) * 60 + RIGHT({{text}}, 2)) MINUTE
        ELSE CAST({{text}} AS DATETIME(6)) END
        """;

    // ScOWL asked for UTC. MySQL does not know what Z means, and MariaDB reads no offset at all.
    private static string WriteMoment(string sql, string text)
    {
        const int OffsetLength = 6;
        if (text.EndsWith('Z'))
        {
            return WriteStart(text.Length - 1);
        }

        int length = text.Length - OffsetLength;
        return length > 0 && text[length] is ('+' or '-') && TimeSpan.TryParseExact(text[(length + 1)..], @"hh\:mm", CultureInfo.InvariantCulture, out TimeSpan offset)
            ? $"({WriteStart(length)} {(text[length] == '+' ? '-' : '+')} INTERVAL {offset.TotalMinutes.ToString(CultureInfo.InvariantCulture)} MINUTE)"
            : sql;

        string WriteStart(int count) => $"CAST(LEFT({sql}, {count.ToString(CultureInfo.InvariantCulture)}) AS DATETIME(6))";
    }
}
