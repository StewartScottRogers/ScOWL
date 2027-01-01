using System.Globalization;
using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.Oracle;

/// <summary>What Oracle writes in its own way.</summary>
/// <param name="types">What the columns hold.</param>
/// <param name="hasLongTexts">
/// Whether an answer can have a text of any length, a CLOB. Oracle cannot compare those, so all texts of the answer are then
/// JSON values, which it compares and sorts by every letter.
/// </param>
internal sealed class OracleDialect(ColumnTypes types, bool hasLongTexts) : SqlDialect
{
    // More letters than this can take more bytes than a short text has.
    private const int LongestShortText = 1_000;

    // More characters than any date with a time and an offset has.
    private const int LongestMoment = 60;

    // In a CLOB, a letter such as an emoji counts as two. This finds each of those.
    private const string DoubleLetters = @"'[' || UNISTR('\D800\DC00') || '-' || UNISTR('\DBFF\DFFF') || ']'";

    public override string BeforeTableAlias => " ";

    protected override string OneRow => " FROM DUAL";

    public override string QuoteIdentifier(string identifier) =>
        $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    // To Oracle, an empty text is NULL. An empty CLOB is not.
    public override string WriteParameter(int number, object value) => value switch
    {
        long or decimal => "CAST(? AS NUMBER)",
        double => "CAST(? AS BINARY_DOUBLE)",
        bool => "CAST(? AS BOOLEAN)",
        "" => "NVL(TO_CLOB(?), EMPTY_CLOB())",
        _ => "?",
    };

    // Oracle's driver gives false for every BOOLEAN, and no offset for a time that has one.
    public override string WriteColumnSlot(string sql, TableName table, string column) => types.Find(table, column) switch
    {
        ColumnType.Text => hasLongTexts ? WriteTextSlot(WriteText(sql)) : sql,
        ColumnType.PaddedText => hasLongTexts ? WriteTextSlot(WriteText($"RTRIM({sql})")) : $"RTRIM({sql})",
        ColumnType.LongText => WriteTextSlot(sql),
        ColumnType.Truth => $"CASE WHEN {sql} THEN 1 WHEN NOT {sql} THEN 0 END",
        ColumnType.MomentWithOffset => $"SYS_EXTRACT_UTC({sql})",
        _ => sql,
    };

    // Oracle's driver takes no long statements, so an empty slot is as short as it can be.
    public override string WriteEmptySlot(string tableSql, TableName table, string column) => types.Find(table, column) switch
    {
        ColumnType.WholeNumber or ColumnType.ExactNumber or ColumnType.Truth => "CAST(NULL AS NUMBER)",
        ColumnType.RealNumber => "CAST(NULL AS BINARY_DOUBLE)",
        ColumnType.Day => "CAST(NULL AS DATE)",
        ColumnType.LongText => WriteTextSlot("NULL"),
        ColumnType.Text or ColumnType.PaddedText => hasLongTexts ? WriteTextSlot("NULL") : "CAST(NULL AS VARCHAR2(1))",
        _ => base.WriteEmptySlot(tableSql, table, column),
    };

    public override string WriteTextSlot(string text) => $"JSON_SCALAR({text})";

    public override string WriteText(string sql) => $"TO_CLOB({sql})";

    public override string WriteNumber(string sql, NumberKind kind) => kind switch
    {
        NumberKind.Whole => $"CAST({sql} AS NUMBER(19, 0))",
        NumberKind.Exact => $"CAST({sql} AS NUMBER)",
        NumberKind.Real => $"CAST({sql} AS BINARY_DOUBLE)",
        _ => throw new NotSupportedException($"Unknown kind of number {kind}."),
    };

    // Oracle stops with an error when a text beside a number or a date is none. But an ontology can link a key that is a
    // number in one table to one that is a text in another, and an IRI can end in anything. Only equality can be decided from
    // the texts: as a text, 10 comes before 9.
    public override (string Left, string Right) WriteSides(ComparedSide left, ComparisonOperator comparison, ComparedSide right)
    {
        if ((left.IsMoment || right.IsMoment) && (IsText(FindType(left)) || IsText(FindType(right))))
        {
            return (WriteAsMoment(left), WriteAsMoment(right));
        }

        bool isEquality = comparison is ComparisonOperator.Equal or ComparisonOperator.NotEqual;
        return IsLongText(left, right) || IsLongText(right, left) || (isEquality && MustBeTexts(left, right))
            ? (WriteLongSide(left), WriteLongSide(right))
            : (WriteSide(left, right), WriteSide(right, left));
    }

    public override string WriteTextLength(string text) =>
        $"(SELECT (LENGTH(r.t) + LENGTH(REGEXP_REPLACE(r.t, {DoubleLetters}, ''))) / 2 FROM (SELECT {text} AS t FROM DUAL) r)";

    // Only a short text counts every letter as one. A long one with letters that count as two would be cut in the wrong place.
    protected override string WriteTextPart(string text, string start, string? length)
    {
        string places = length is null ? WriteSmall(start) : $"{WriteSmall(start)}, {WriteSmall(length)}";
        return $"""
            CASE WHEN {text} IS NULL OR {start} IS NULL THEN NULL
            WHEN LENGTH({text}) <= {LongestShortText} THEN NVL(TO_CLOB(SUBSTR(TO_CHAR({text}), {places})), EMPTY_CLOB())
            WHEN REGEXP_LIKE({text}, {DoubleLetters}) THEN TO_CLOB(TO_NUMBER('ScOWL cannot take a part of a long text with emoji'))
            ELSE NVL(SUBSTR({text}, {places}), EMPTY_CLOB()) END
            """;
    }

    // Oracle leaves out a text that is NULL, but nothing can be made of a missing text.
    public override string WriteJoinedText(IReadOnlyList<string> texts)
    {
        string[] names = [.. Enumerable.Range(0, texts.Count).Select(number => $"r.p{number.ToString(CultureInfo.InvariantCulture)}")];
        string parts = string.Join(", ", texts.Select((text, number) => $"{text} AS p{number.ToString(CultureInfo.InvariantCulture)}"));
        return $"(SELECT CASE WHEN {string.Join(" AND ", names.Select(name => $"{name} IS NOT NULL"))} THEN {string.Join(" || ", names)} END FROM (SELECT {parts} FROM DUAL) r)";
    }

    // To Oracle, a text with nothing left in it can be NULL, which is no text at all.
    // The text is named once: written twice, each REPLACE around another one would double the SQL.
    public override string WriteReplacedText(Func<string> writeText, Func<string> writePattern, Func<string> writeReplacement) =>
        $"(SELECT CASE WHEN r.t IS NOT NULL THEN NVL(REPLACE(r.t, r.p, r.w), EMPTY_CLOB()) END FROM (SELECT {writeText()} AS t, {writePattern()} AS p, {writeReplacement()} AS w FROM DUAL) r)";

    public override string WriteDatePart(string date, DatePart part) => $"EXTRACT({part.ToString().ToUpperInvariant()} FROM CAST({date} AS TIMESTAMP))";

    // Oracle finds an empty text nowhere. Only one place is left for a text that must be at the end.
    public override string WriteTextMatch(TextPlace place, Func<string> writeWhole, Func<string> writePart) => place switch
    {
        TextPlace.Anywhere => $"(LENGTH({writePart()}) = 0 OR INSTR({writeWhole()}, {writePart()}) > 0)",
        TextPlace.Start => $"(LENGTH({writePart()}) = 0 OR INSTR({writeWhole()}, {writePart()}) = 1)",
        TextPlace.End => $"(LENGTH({writePart()}) = 0 OR INSTR({writeWhole()}, {writePart()}, GREATEST(LENGTH({writeWhole()}) - LENGTH({writePart()}) + 1, 1)) > 0)",
        _ => throw new NotSupportedException($"Unknown place {place}."),
    };

    // To Oracle, NULL is larger than every value unless it is told otherwise.
    public override string WriteDirection(bool isDescending) => isDescending ? " DESC NULLS LAST" : " NULLS FIRST";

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

    public override string WritePaging(long offset, long? limit) => limit is null ? $"OFFSET {offset} ROWS" : $"OFFSET {offset} ROWS FETCH NEXT {limit} ROWS ONLY";

    private static string WriteSmall(string number) => $"LEAST({number}, {int.MaxValue})";

    private ColumnType FindType(ComparedSide side) => side switch
    {
        { Column: (TableName table, string column) } => types.Find(table, column),
        { Value: long } => ColumnType.WholeNumber,
        { Value: decimal } => ColumnType.ExactNumber,
        { Value: double } => ColumnType.RealNumber,
        { Value: bool } => ColumnType.Truth,
        _ => ColumnType.Other,
    };

    private bool IsLongText(ComparedSide side, ComparedSide other) =>
        side.IsMadeText || side.Value is string { Length: 0 or > LongestShortText } || IsJson(side, other) || (!side.IsOutput && FindType(side) == ColumnType.LongText);

    // An answer's own text already is what this would make of it.
    private bool IsJson(ComparedSide side, ComparedSide other) => side.IsOutput && hasLongTexts
        && (IsText(FindType(side)) || (side.Column is null && (other.Value is string || other.IsMadeText)));

    private static bool IsText(ColumnType type) => type is ColumnType.Text or ColumnType.PaddedText or ColumnType.LongText;

    private string WriteLongSide(ComparedSide side) =>
        side.IsOutput && hasLongTexts && (side.Column is null || IsText(FindType(side))) ? side.Sql : WriteTextSlot(WriteText(Trim(side)));

    private string Trim(ComparedSide side) => FindType(side) == ColumnType.PaddedText && !side.IsOutput ? $"RTRIM({side.Sql})" : side.Sql;

    private bool MustBeTexts(ComparedSide left, ComparedSide right)
    {
        ColumnType leftType = FindType(left);
        ColumnType rightType = FindType(right);
        return IsTextBeside(left, leftType, rightType) || IsTextBeside(right, rightType, leftType);
    }

    // A text that can be a value of the column beside it is one. The 7 in an IRI is, beside a column of numbers.
    private static bool IsTextBeside(ComparedSide side, ColumnType type, ColumnType otherType) => (side.Value, otherType) switch
    {
        (string text, ColumnType.WholeNumber) => !KeyText.IsWholeNumber(text),
        (string text, ColumnType.ExactNumber or ColumnType.RealNumber) => !decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _),
        (string text, ColumnType.Day or ColumnType.Moment or ColumnType.MomentWithOffset) => !IsMoment(text),
        (string, ColumnType.Truth or ColumnType.Other) => true,
        _ => IsText(type) && otherType != ColumnType.Other && !IsText(otherType),
    };

    private string WriteSide(ComparedSide side, ComparedSide other) => (side.Value, FindType(other)) switch
    {
        (string, ColumnType.WholeNumber or ColumnType.ExactNumber) => $"TO_NUMBER({side.Sql})",
        (string, ColumnType.RealNumber) => $"TO_BINARY_DOUBLE({side.Sql})",
        (string text, ColumnType.Day or ColumnType.Moment or ColumnType.MomentWithOffset) => WriteMoment(side.Sql, text),
        _ when FindType(side) == ColumnType.MomentWithOffset && !side.IsOutput => $"SYS_EXTRACT_UTC({side.Sql})",
        _ => Trim(side),
    };

    private string WriteAsMoment(ComparedSide side) => (side.Value, FindType(side)) switch
    {
        (string text, _) when !IsMoment(text) => $"TO_TIMESTAMP(CASE WHEN 1 = 0 THEN {side.Sql} END)",
        (string text, _) => WriteMoment(side.Sql, text),
        (_, ColumnType type) when IsText(type) => WriteStoredMoment(side.IsOutput && hasLongTexts ? $"JSON_VALUE({side.Sql}, '$')" : side.Sql),
        (_, ColumnType.MomentWithOffset) when !side.IsOutput => $"SYS_EXTRACT_UTC({side.Sql})",
        _ => side.Sql,
    };

    // A text without an offset would get that of the connection, so it is given that of UTC.
    private static string WriteStoredMoment(string sql)
    {
        const string Offset = @"[+-]\d\d:\d\d";
        string text = $"RTRIM(TO_CHAR(SUBSTR({sql}, 1, {LongestMoment})))";
        string start = $"REPLACE(REPLACE({text}, 'T', ' '), 'Z', '')";
        return $$"""
            CASE WHEN REGEXP_LIKE({{text}}, '^\d{4}-\d\d-\d\d[T ]\d\d:\d\d:\d\d(\.\d+)?(Z|{{Offset}})?$')
            THEN SYS_EXTRACT_UTC(TO_TIMESTAMP_TZ({{start}} || CASE WHEN REGEXP_LIKE({{text}}, '{{Offset}}$') THEN '' ELSE '+00:00' END
            DEFAULT NULL ON CONVERSION ERROR, 'YYYY-MM-DD HH24:MI:SS.FFTZH:TZM')) END
            """;
    }

    private static string WriteMoment(string sql, string text)
    {
        int time = text.IndexOf('T', StringComparison.Ordinal);
        if (time < 0)
        {
            return $"TO_TIMESTAMP({sql}, 'YYYY-MM-DD')";
        }

        // Before the T, a minus sign only divides the date.
        bool hasOffset = text.AsSpan(time).IndexOfAny('Z', '+', '-') >= 0;
        string format = $"YYYY-MM-DD\"T\"HH24:MI:SS{(text.Contains('.', StringComparison.Ordinal) ? ".FF" : string.Empty)}";
        return hasOffset
            ? $"SYS_EXTRACT_UTC(TO_TIMESTAMP_TZ(REPLACE({sql}, 'Z', '+00:00'), '{format}TZH:TZM'))"
            : $"TO_TIMESTAMP({sql}, '{format}')";
    }

    private static bool IsMoment(string text) =>
        DateTimeOffset.TryParseExact(text, ["yyyy-MM-dd", "yyyy-MM-ddTHH:mm:ss.FFFFFFFK"], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _);
}
