using System.Globalization;
using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.Sqlite;

/// <summary>What SQLite writes in its own way.</summary>
internal sealed class SqliteDialect(ColumnKinds kinds) : SqlDialect
{
    public override string QuoteIdentifier(string identifier) =>
        $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    // To SQLite, 2025-01-02 03:04:05 and 2025-01-02T03:04:05 are two different texts. It has no type for times, so
    // a column of any type can hold them, and often only the ontology says that it does.
    public override (string Left, string Right) WriteSides(ComparedSide left, ComparisonOperator comparison, ComparedSide right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        // A word is larger than every number to SQLite. It is equal to none, so = stays as it is, and can use an index. So
        // does a key from an IRI, whose text SQLite reads as a number only beside the column itself.
        if (comparison != ComparisonOperator.Equal && left.Value is not string && right.Value is not string)
        {
            left = WithoutWords(left);
            right = WithoutWords(right);
        }

        bool isMomentColumn = (left.Column ?? right.Column) is (TableName table, string column) && kinds.Find(table, column) == ColumnKind.Moment;
        return isMomentColumn || left.IsMoment || right.IsMoment ? (WriteMoment(left.Sql), WriteMoment(right.Sql)) : (left.Sql, right.Sql);
    }

    private ComparedSide WithoutWords(ComparedSide side) =>
        side.Column is (TableName table, string column) && kinds.Find(table, column) is ColumnKind.Whole or ColumnKind.Exact or ColumnKind.Real
            ? side with { Sql = $"{NumberFunction.Name}({side.Sql})" }
            : side;

    // A column can be made with NOCASE. Beside a column of numbers, SQLite reads a text such as 01 or 1e0 as a number too. But
    // such a column can also hold a text that is no number.
    public override KeyMatch MatchKey(TableName table, string column, string text) => kinds.Find(table, column) switch
    {
        ColumnKind.AsStored => KeyMatch.ByLetter,
        ColumnKind.Whole or ColumnKind.Exact or ColumnKind.Real when !KeyText.IsNumber(text) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? KeyMatch.Never : KeyMatch.ByLetter,
        _ => KeyMatch.ByValue,
    };

    public override string WriteRowCount() => "COUNT(*)";

    public override string WriteAggregate(AggregateFunction function, string column, bool isDistinct)
    {
        string distinct = isDistinct ? "DISTINCT " : string.Empty;
        return function switch
        {
            AggregateFunction.Count => $"COUNT({distinct}{column})",
            AggregateFunction.Sum => $"SUM({distinct}{NumberFunction.Name}({column}))",
            AggregateFunction.Average => $"AVG({distinct}{NumberFunction.Name}({column}))",
            AggregateFunction.Minimum => $"MIN({column})",
            AggregateFunction.Maximum => $"MAX({column})",
            _ => throw new NotSupportedException($"Unknown calculation {function}."),
        };
    }

    public override string WriteNumber(string sql, NumberKind kind) => $"CAST({NumberFunction.Name}({sql}) AS {(kind == NumberKind.Whole ? "INTEGER" : "REAL")})";

    // SQLite has no exact decimals: to it, 3 times 0.1 is 0.30000000000000004. Rounding makes that 0.3 again.
    public override string WriteArithmetic(string left, ArithmeticOperator operation, string right, NumberKind kind)
    {
        string result = base.WriteArithmetic(left, operation, right, kind);
        return kind == NumberKind.Exact ? $"round({result}, 10)" : result;
    }

    // SQLite's own LOWER and UPPER know only the letters A to Z.
    public override string WriteLetterCase(string text, bool isUpper) => $"{(isUpper ? LetterCaseFunctions.Upper : LetterCaseFunctions.Lower)}({text})";

    // Many SQLite libraries read these numbers as 32 bits, and cut off the rest. No text is that long.
    protected override string WriteTextPart(string text, string start, string? length) =>
        base.WriteTextPart(text, WriteSmall(start), length is null ? null : WriteSmall(length));

    private static string WriteSmall(string number) => $"min({number}, {int.MaxValue})";

    // Not every SQLite library has FLOOR.
    public override string WriteRounded(string number) => $"{RoundingFunction.Name}({number})";

    // Not every SQLite library has FLOOR. A CAST keeps every digit of a whole number that has no more than 64 bits.
    public override string WriteIsWholeNumber(Func<string> writeNumber) => $"{writeNumber()} = CAST({writeNumber()} AS INTEGER)";

    public override string WriteIsNumberText(Func<string> writeText, NumberKind kind) => $"{WriteTextNumber(writeText, kind)} IS NOT NULL";

    public override string WriteTextNumber(Func<string> writeText, NumberKind kind) =>
        $"{(kind == NumberKind.Whole ? TextNumberFunctions.Whole : TextNumberFunctions.Exact)}({writeText()})";

    // Without its time, because a time zone after that would make SQLite turn the date into another one.
    public override string WriteDatePart(string date, DatePart part) => part switch
    {
        DatePart.Year => $"strftime('%Y', substr({date}, 1, 10))",
        DatePart.Month => $"strftime('%m', substr({date}, 1, 10))",
        DatePart.Day => $"strftime('%d', substr({date}, 1, 10))",
        _ => throw new NotSupportedException($"Unknown part {part}."),
    };

    // LIKE takes A and a for the same letter, and % for any text, so it cannot be used.
    public override string WriteTextMatch(TextPlace place, Func<string> writeWhole, Func<string> writePart) => place switch
    {
        TextPlace.Anywhere => $"instr({writeWhole()}, {writePart()}) > 0",
        TextPlace.Start => $"instr({writeWhole()}, {writePart()}) = 1",
        TextPlace.End => $"({writePart()} = '' OR substr({writeWhole()}, -length({writePart()})) = {writePart()} COLLATE BINARY)",
        _ => throw new NotSupportedException($"Unknown place {place}."),
    };

    private static string WriteMoment(string sql) => $"strftime('%Y-%m-%d %H:%M:%f', {sql})";

    // SQLite wants a limit before it takes an offset, and -1 means none.
    public override string WritePaging(long offset, long? limit) => $"LIMIT {limit ?? -1} OFFSET {offset}";
}
