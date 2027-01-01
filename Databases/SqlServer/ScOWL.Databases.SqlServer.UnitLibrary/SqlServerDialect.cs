using System.Globalization;
using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.SqlServer;

/// <summary>What SQL Server writes in its own way.</summary>
public sealed class SqlServerDialect : SqlDialect
{
    // Compares texts by their code, so that capitals and small letters differ.
    private const string ByCode = "COLLATE Latin1_General_100_BIN2";

    // Counts a character once, also when it takes two places in UTF-16.
    private const string ByCharacter = "COLLATE Latin1_General_100_CI_AS_SC";

    private readonly Func<TableName, string, ColumnType> _findType;

    /// <summary>Creates a dialect that knows nothing about the types of columns.</summary>
    public SqlServerDialect()
        : this((_, _) => ColumnType.Other)
    {
    }

    /// <summary>Creates a dialect.</summary>
    /// <param name="findType">Finds the type of a column. It is asked only when a text or a date with a time is compared.</param>
    internal SqlServerDialect(Func<TableName, string, ColumnType> findType) => _findType = findType;

    /// <inheritdoc/>
    public override (string Left, string Right) WriteSides(ComparedSide left, ComparisonOperator comparison, ComparedSide right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        if ((left.IsMoment || right.IsMoment) && (IsTextColumn(left) || IsTextColumn(right)))
        {
            return (WriteMoment(left), WriteMoment(right));
        }

        return base.WriteSides(WriteWholeNumber(left, right), comparison, WriteWholeNumber(right, left));
    }

    /// <inheritdoc/>
    public override KeyMatch MatchKey(TableName table, string column, string text)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        return _findType(table, column) switch
        {
            ColumnType.Text => KeyMatch.ByLetter,
            ColumnType.WholeNumber when !KeyText.IsWholeNumber(text) => KeyMatch.Never,
            ColumnType.Number when !KeyText.IsNumber(text) => KeyMatch.Never,
            ColumnType.Identifier when !KeyText.IsGuid(text, isUpper: true) => KeyMatch.Never,
            ColumnType.Truth when text is not ("true" or "false") => KeyMatch.Never,
            ColumnType.Moment when !DateTimeOffset.TryParse(text, culture, out _) => KeyMatch.Never,
            _ => KeyMatch.ByValue,
        };
    }

    // SQL Server stops with an error when a text beside an int is too large for it.
    private ComparedSide WriteWholeNumber(ComparedSide side, ComparedSide other) =>
        side.Value is string text && KeyText.IsWholeNumber(text) && other.Column is (TableName table, string column) && _findType(table, column) == ColumnType.WholeNumber
            ? side with { Sql = $"CAST({side.Sql} AS bigint)" }
            : side;

    private bool IsTextColumn(ComparedSide side) => side.Column is (TableName table, string column) && _findType(table, column) == ColumnType.Text;

    // Every language of SQL Server reads this type in the same way, and it compares two offsets as moments. TRY_CAST makes
    // a text that is no time NULL.
    private string WriteMoment(ComparedSide side) => IsTextColumn(side)
        ? $"CASE WHEN {side.Sql} LIKE '____-__-__[T ]__:__:__%' THEN TRY_CAST(CAST({side.Sql} AS nvarchar(max)) AS datetimeoffset) END"
        : $"TRY_CAST({side.Sql} AS datetimeoffset)";

    /// <inheritdoc/>
    public override string QuoteIdentifier(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        return $"[{identifier.Replace("]", "]]", StringComparison.Ordinal)}]";
    }

    /// <inheritdoc/>
    public override string WriteRowCount() => "COUNT_BIG(*)";

    /// <inheritdoc/>
    public override string WriteAggregate(AggregateFunction function, string column, bool isDistinct)
    {
        string distinct = isDistinct ? "DISTINCT " : string.Empty;
        return function switch
        {
            AggregateFunction.Count => $"COUNT_BIG({distinct}{column})",

            // The sum of an int column is an int too, which overflows. Adding a bigint 0 widens it and leaves other types as they are.
            AggregateFunction.Sum => $"SUM({distinct}{column} + CAST(0 AS bigint))",

            // The average of an int column loses its fraction, unless the values are made decimal first.
            AggregateFunction.Average => $"AVG({distinct}{column} * 1.0)",
            AggregateFunction.Minimum => $"MIN({column})",
            AggregateFunction.Maximum => $"MAX({column})",
            _ => throw new NotSupportedException($"Unknown calculation {function}."),
        };
    }

    // A decimal type in a CAST needs a fixed number of digits, which could cut some off. Multiplying by a decimal 1 keeps
    // them all, and turns money into a decimal: by itself, money rounds every result to four digits.
    /// <inheritdoc/>
    public override string WriteNumber(string sql, NumberKind kind) => kind switch
    {
        NumberKind.Whole => $"CAST({sql} AS bigint)",
        NumberKind.Exact => $"({sql} * CAST(1 AS decimal(1, 0)))",
        NumberKind.Real => $"CAST({sql} AS float)",
        _ => throw new NotSupportedException($"Unknown kind of number {kind}."),
    };

    // Two columns can have different collations, which SQL Server refuses to mix, so every text gets the database's own.
    /// <inheritdoc/>
    public override string WriteText(string sql) => $"CAST({sql} AS nvarchar(max)) COLLATE DATABASE_DEFAULT";

    /// <inheritdoc/>
    public override string WriteJoinedText(IReadOnlyList<string> texts) => $"({string.Join(" + ", texts)})";

    // LEN leaves out spaces at the end, so a bar is put after them.
    /// <inheritdoc/>
    public override string WriteTextLength(string text) => $"(LEN(({text} + N'|') {ByCharacter}) - 1)";

    // SUBSTRING always wants a length. No text has more characters than bytes.
    /// <inheritdoc/>
    protected override string WriteTextPart(string text, string start, string? length) =>
        $"SUBSTRING({text} {ByCharacter}, {start}, {length ?? $"DATALENGTH({text})"}) COLLATE DATABASE_DEFAULT";

    /// <inheritdoc/>
    public override string WriteDatePart(string date, DatePart part) => $"{part.ToString().ToUpperInvariant()}(CAST({date} AS date))";

    // LEFT, RIGHT and = ignore spaces at the end, and CHARINDEX never finds an empty text. A bar in front of both texts
    // makes the second one never empty, and lets it be found at the start.
    /// <inheritdoc/>
    public override string WriteTextMatch(TextPlace place, Func<string> writeWhole, Func<string> writePart)
    {
        ArgumentNullException.ThrowIfNull(writeWhole);
        ArgumentNullException.ThrowIfNull(writePart);
        return place switch
        {
            TextPlace.Anywhere => $"(DATALENGTH({writePart()}) = 0 OR CHARINDEX(({writePart()}) {ByCode}, ({writeWhole()}) {ByCode}) > 0)",
            TextPlace.Start => $"CHARINDEX((N'|' + {writePart()}) {ByCode}, (N'|' + {writeWhole()}) {ByCode}) = 1",
            TextPlace.End => $"CHARINDEX((N'|' + REVERSE({writePart()})) {ByCode}, (N'|' + REVERSE({writeWhole()})) {ByCode}) = 1",
            _ => throw new NotSupportedException($"Unknown place {place}."),
        };
    }

    // The database's collation can take capitals for small letters.
    /// <inheritdoc/>
    public override string WriteReplacedText(Func<string> writeText, Func<string> writePattern, Func<string> writeReplacement)
    {
        ArgumentNullException.ThrowIfNull(writeText);
        ArgumentNullException.ThrowIfNull(writePattern);
        ArgumentNullException.ThrowIfNull(writeReplacement);
        return $"REPLACE(({writeText()}) {ByCode}, ({writePattern()}) {ByCode}, ({writeReplacement()}) {ByCode}) COLLATE DATABASE_DEFAULT";
    }

    // There are no regular expressions, so the signs are counted. TRY_CAST by itself makes 0 of an empty text.
    /// <inheritdoc/>
    public override string WriteIsNumberText(Func<string> writeText, NumberKind kind)
    {
        ArgumentNullException.ThrowIfNull(writeText);
        string text = $"SELECT {WriteTrimmed(writeText())} AS t";
        string digits = $"SELECT CASE WHEN s.t LIKE N'[+-]%' THEN STUFF(s.t, 1, 1, N'') ELSE s.t END {ByCode} AS u FROM ({text}) AS s";
        string isNumber = kind == NumberKind.Whole
            ? "DATALENGTH(r.u) BETWEEN 2 AND 36 AND r.u NOT LIKE N'%[^0-9]%'"
            : "r.u NOT LIKE N'%[^0-9.]%' AND r.u NOT LIKE N'%.%.%' AND r.u LIKE N'%[0-9]%' AND CHARINDEX(N'.', r.u + N'.') <= 19"
                + " AND (CHARINDEX(N'.', r.u) = 0 OR DATALENGTH(r.u) / 2 - CHARINDEX(N'.', r.u) <= 10)";
        return $"EXISTS (SELECT 1 FROM ({digits}) AS r WHERE {isNumber})";
    }

    /// <inheritdoc/>
    public override string WriteTextNumber(Func<string> writeText, NumberKind kind)
    {
        ArgumentNullException.ThrowIfNull(writeText);
        return $"TRY_CAST({WriteTrimmed(writeText())} AS {(kind == NumberKind.Whole ? "bigint" : "decimal(28, 10)")})";
    }

    private static string WriteTrimmed(string text) => $"TRIM(NCHAR(32) + NCHAR(9) + NCHAR(10) + NCHAR(13) FROM {text})";

    /// <inheritdoc/>
    public override string WritePaging(long offset, long? limit) => limit switch
    {
        null => $"OFFSET {offset} ROWS",

        // SQL Server refuses to fetch 0 rows, so skip more rows than any table has.
        0 => $"OFFSET {long.MaxValue} ROWS",
        _ => $"OFFSET {offset} ROWS FETCH NEXT {limit} ROWS ONLY",
    };
}
