using System.Globalization;
using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.PostgreSql;

/// <summary>What PostgreSQL writes in its own way.</summary>
internal sealed class PostgreSqlDialect(ColumnTypes types) : SqlDialect
{
    public override string QuoteIdentifier(string identifier) =>
        $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    // Without a type, PostgreSQL takes the type of the column beside it. That suits texts, which can also hold a date or
    // part of an IRI. A number must keep its own type: 1.5 is a fair question about a column of whole numbers.
    public override string WriteParameter(int number, object value)
    {
        string type = value switch
        {
            long => "::bigint",
            decimal => "::numeric",
            double => "::double precision",
            bool => "::boolean",
            _ => string.Empty,
        };
        return $"${number.ToString(CultureInfo.InvariantCulture)}{type}";
    }

    // PostgreSQL refuses to compare a number with a text. But an ontology can link a key that is a number in one table to
    // one that is a text in another, and an IRI can end in anything. Only equality can be decided from the texts: as a
    // text, 10 comes before 9.
    public override (string Left, string Right) WriteSides(ComparedSide left, ComparisonOperator comparison, ComparedSide right)
    {
        if ((left.IsMoment || right.IsMoment) && (IsTextColumn(left) || IsTextColumn(right)))
        {
            return (WriteMoment(left), WriteMoment(right));
        }

        ColumnType leftType = FindType(left, right);
        ColumnType rightType = FindType(right, left);
        bool isEquality = comparison is ComparisonOperator.Equal or ComparisonOperator.NotEqual;
        bool canBeTexts = HasOneText(leftType) && HasOneText(rightType);
        return isEquality && canBeTexts && leftType != rightType
            ? ($"{left.Sql}::text", $"{right.Sql}::text")
            : (WriteSide(left, leftType), WriteSide(right, rightType));
    }

    public override KeyMatch MatchKey(TableName table, string column, string text) => types.Find((table, column)) switch
    {
        ColumnType.WholeNumber when !KeyText.IsWholeNumber(text) => KeyMatch.Never,
        ColumnType.Number when !KeyText.IsNumber(text) => KeyMatch.Never,
        ColumnType.Uuid when !KeyText.IsGuid(text, isUpper: false) => KeyMatch.Never,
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

    public override string WriteNumber(string sql, NumberKind kind) => kind switch
    {
        NumberKind.Whole => $"{sql}::bigint",
        NumberKind.Exact => $"{sql}::numeric",
        NumberKind.Real => $"{sql}::double precision",
        _ => throw new NotSupportedException($"Unknown kind of number {kind}."),
    };

    // Two columns can have different collations, which PostgreSQL refuses to mix, so every text gets the database's own.
    public override string WriteText(string sql) => $"({sql}::text COLLATE \"default\")";

    // substr takes only numbers of 32 bits, and no text is that long.
    protected override string WriteTextPart(string text, string start, string? length) => length is null
        ? $"substr({text}, {WriteSmall(start)}) COLLATE \"default\""
        : $"substr({text}, {WriteSmall(start)}, {WriteSmall(length)}) COLLATE \"default\"";

    public override string WriteDatePart(string date, DatePart part) => $"EXTRACT({part.ToString().ToUpperInvariant()} FROM {date}::timestamp)";

    // A collation of the database's own can take two texts for the same that are not. Every text already names a collation,
    // and PostgreSQL stops at two that differ, so all three get the one of bytes.
    public override string WriteReplacedText(Func<string> writeText, Func<string> writePattern, Func<string> writeReplacement) =>
        $"replace({writeText()} COLLATE \"C\", {writePattern()} COLLATE \"C\", {writeReplacement()} COLLATE \"C\") COLLATE \"default\"";

    public override string WriteIsNumberText(Func<string> writeText, NumberKind kind)
    {
        string pattern = kind == NumberKind.Whole ? @"^[+-]?[0-9]{1,18}$" : @"^[+-]?([0-9]{1,18}(\.[0-9]{0,10})?|\.[0-9]{1,10})$";
        return $"{WriteTrimmed(writeText())} ~ '{pattern}'";
    }

    public override string WriteTextNumber(Func<string> writeText, NumberKind kind) =>
        $"{WriteTrimmed(writeText())}::{(kind == NumberKind.Whole ? "bigint" : "numeric")}";

    private static string WriteTrimmed(string text) => $@"btrim({text}, E' \t\r\n')";

    private bool IsTextColumn(ComparedSide side) => side.Column is (TableName table, string column) && types.Find((table, column)) == ColumnType.Text;

    // PostgreSQL stops with an error at a text that is no time, unless it is asked first. ScOWL's connection is in UTC.
    private string WriteMoment(ComparedSide side)
    {
        if (side.Value is not string && !IsTextColumn(side))
        {
            return $"{side.Sql}::timestamptz";
        }

        string text = $"{side.Sql}::text";
        return $@"CASE WHEN {text} ~ '^\d{{4}}-\d\d-\d\d[T ]\d\d:\d\d:\d\d' AND pg_input_is_valid({text}, 'timestamptz') THEN {text}::timestamptz END";
    }

    // As texts, 20 and 20.00 are different.
    private static bool HasOneText(ColumnType type) => type is not (ColumnType.Other or ColumnType.Number);

    private static string WriteSmall(string number) => $"LEAST({number}, {int.MaxValue})::integer";

    public override string WriteTextMatch(TextPlace place, Func<string> writeWhole, Func<string> writePart) => place switch
    {
        TextPlace.Anywhere => $"strpos({writeWhole()}, {writePart()}) > 0",
        TextPlace.Start => $"starts_with({writeWhole()}, {writePart()})",
        TextPlace.End => $"right({writeWhole()}, length({writePart()})) = {writePart()}",
        _ => throw new NotSupportedException($"Unknown place {place}."),
    };

    private ColumnType FindType(ComparedSide side, ComparedSide other) => side switch
    {
        { Column: (TableName table, string column) } => types.Find((table, column)),
        { Value: long } => ColumnType.WholeNumber,
        { Value: string text } when other.Column is (TableName table, string column) => FindTypeBeside(text, types.Find((table, column))),
        _ => ColumnType.Other,
    };

    // A text that can be a value of the column beside it is one. "2025-01-02" beside a date is, and PostgreSQL knows that itself.
    private static ColumnType FindTypeBeside(string text, ColumnType columnType) => columnType switch
    {
        ColumnType.WholeNumber when !KeyText.IsWholeNumber(text) => ColumnType.Text,
        ColumnType.Uuid when !Guid.TryParseExact(text, "D", out _) => ColumnType.Text,
        _ => columnType,
    };

    // The number in an IRI can be too large for the column beside it, which is no error but simply no match.
    private static string WriteSide(ComparedSide side, ColumnType type) =>
        side.Value is string && type == ColumnType.WholeNumber ? $"{side.Sql}::bigint" : side.Sql;

    // To PostgreSQL, NULL is larger than every value unless it is told otherwise.
    public override string WriteDirection(bool isDescending) => isDescending ? " DESC NULLS LAST" : " NULLS FIRST";

    public override string WritePaging(long offset, long? limit) => limit is null ? $"OFFSET {offset}" : $"LIMIT {limit} OFFSET {offset}";
}
