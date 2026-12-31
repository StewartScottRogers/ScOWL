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

    private readonly Func<TableName, string, bool> _isTextColumn;

    /// <summary>Creates a dialect that knows nothing about the types of columns.</summary>
    public SqlServerDialect()
        : this((_, _) => false)
    {
    }

    /// <summary>Creates a dialect.</summary>
    /// <param name="isTextColumn">Tells whether a column holds texts. It is asked only when a date with a time is compared.</param>
    internal SqlServerDialect(Func<TableName, string, bool> isTextColumn) => _isTextColumn = isTextColumn;

    /// <inheritdoc/>
    public override (string Left, string Right) WriteSides(ComparedSide left, ComparisonOperator comparison, ComparedSide right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return (left.IsMoment || right.IsMoment) && (IsTextColumn(left) || IsTextColumn(right))
            ? (WriteMoment(left), WriteMoment(right))
            : base.WriteSides(left, comparison, right);
    }

    private bool IsTextColumn(ComparedSide side) => side.Column is (TableName table, string column) && _isTextColumn(table, column);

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

    /// <inheritdoc/>
    public override string WritePaging(long offset, long? limit) => limit switch
    {
        null => $"OFFSET {offset} ROWS",

        // SQL Server refuses to fetch 0 rows, so skip more rows than any table has.
        0 => $"OFFSET {long.MaxValue} ROWS",
        _ => $"OFFSET {offset} ROWS FETCH NEXT {limit} ROWS ONLY",
    };
}
