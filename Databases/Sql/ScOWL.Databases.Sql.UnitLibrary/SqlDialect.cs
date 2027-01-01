using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sql;

/// <summary>What one SQL database writes in its own way.</summary>
public abstract class SqlDialect
{
    /// <summary>Quotes the name of a table or column, so that it can never be read as SQL.</summary>
    /// <param name="identifier">The name.</param>
    /// <returns>The quoted name.</returns>
    public abstract string QuoteIdentifier(string identifier);

    /// <summary>
    /// Writes both sides of a comparison so that equal values are written in one way. Many databases do this by
    /// themselves.
    /// </summary>
    /// <param name="left">The left side.</param>
    /// <param name="comparison">How they are compared.</param>
    /// <param name="right">The right side.</param>
    /// <returns>The SQL of each side.</returns>
    public virtual (string Left, string Right) WriteSides(ComparedSide left, ComparisonOperator comparison, ComparedSide right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return (left.Sql, right.Sql);
    }

    /// <summary>Tells how to find the rows whose column has the text of an IRI.</summary>
    /// <param name="table">The table.</param>
    /// <param name="column">The column.</param>
    /// <param name="text">The text.</param>
    /// <returns>How to find them.</returns>
    public virtual KeyMatch MatchKey(TableName table, string column, string text) => KeyMatch.ByValue;

    /// <summary>Writes the place of a value that is sent beside the SQL.</summary>
    /// <param name="number">Which value it is, from 1.</param>
    /// <param name="value">The value. It must not become part of the SQL.</param>
    /// <returns>The SQL.</returns>
    public virtual string WriteParameter(int number, object value) => "?";

    /// <summary>Gets what stands between a table and the name that the question gives it.</summary>
    public virtual string BeforeTableAlias => " AS ";

    /// <summary>Gets what follows a SELECT that reads no table, starting with a space. Most databases need nothing.</summary>
    protected virtual string OneRow => string.Empty;

    /// <summary>Writes a column of the answer. The database must tell equal values of it by themselves.</summary>
    /// <param name="sql">The column, already written as SQL.</param>
    /// <param name="table">Its table.</param>
    /// <param name="column">Its name.</param>
    /// <returns>The SQL.</returns>
    public virtual string WriteColumnSlot(string sql, TableName table, string column) => sql;

    /// <summary>
    /// Writes NULL with the type of a column. A plain NULL has no type, and in a UNION of three or more blocks some
    /// databases then guess wrong. The SQL here reads no row of the column.
    /// </summary>
    /// <param name="table">The table, already written as SQL.</param>
    /// <param name="column">The column, already written as SQL.</param>
    /// <returns>The SQL.</returns>
    public virtual string WriteEmptyColumn(string table, string column) => $"(SELECT e.{column} FROM {table}{BeforeTableAlias}e WHERE 1 = 0)";

    /// <summary>Writes a slot that this block leaves empty, but another one fills from a column.</summary>
    /// <param name="tableSql">The table, as SQL.</param>
    /// <param name="table">The column's table.</param>
    /// <param name="column">The column's name.</param>
    /// <returns>The SQL.</returns>
    public virtual string WriteEmptySlot(string tableSql, TableName table, string column) =>
        WriteColumnSlot(WriteEmptyColumn(tableSql, QuoteIdentifier(column)), table, column);

    /// <summary>Writes a made text of the answer. The database must tell equal texts by themselves.</summary>
    /// <param name="text">The text, already written as SQL.</param>
    /// <returns>The SQL.</returns>
    public virtual string WriteTextSlot(string text) => text;

    /// <summary>Writes a value as a text of any length, which the other text methods can use.</summary>
    /// <param name="sql">The value, already written as SQL. It can be NULL.</param>
    /// <returns>The SQL.</returns>
    public virtual string WriteText(string sql) => $"CAST({sql} AS TEXT)";

    /// <summary>Writes a number as one of the given kind, without losing any of it.</summary>
    /// <param name="sql">The number, already written as SQL. It can be NULL.</param>
    /// <param name="kind">The kind.</param>
    /// <returns>The SQL.</returns>
    public abstract string WriteNumber(string sql, NumberKind kind);

    /// <summary>Writes a calculation with two numbers of the same kind.</summary>
    /// <param name="left">The left side, already written as SQL.</param>
    /// <param name="operation">What to do with them. Dividing by zero must give NULL.</param>
    /// <param name="right">The right side, already written as SQL.</param>
    /// <param name="kind">The kind of both sides and of the result.</param>
    /// <returns>The SQL.</returns>
    public virtual string WriteArithmetic(string left, ArithmeticOperator operation, string right, NumberKind kind) => operation switch
    {
        ArithmeticOperator.Add => $"({left} + {right})",
        ArithmeticOperator.Subtract => $"({left} - {right})",
        ArithmeticOperator.Multiply => $"({left} * {right})",
        ArithmeticOperator.Divide => $"({left} / NULLIF({right}, 0))",
        _ => throw new NotSupportedException($"Unknown calculation {operation}."),
    };

    /// <summary>Writes a text in capitals or in small letters.</summary>
    /// <param name="text">The text, already written as SQL.</param>
    /// <param name="isUpper">Whether to use capitals.</param>
    /// <returns>The SQL.</returns>
    public virtual string WriteLetterCase(string text, bool isUpper) => $"{(isUpper ? "UPPER" : "LOWER")}({text})";

    /// <summary>Writes how many characters a text has. One that takes two places in UTF-16 counts once.</summary>
    /// <param name="text">The text, already written as SQL.</param>
    /// <returns>The SQL.</returns>
    public virtual string WriteTextLength(string text) => $"LENGTH({text})";

    /// <summary>
    /// Writes a part of a text. Databases disagree about places before the first character and about lengths below zero,
    /// so the SQL here gives <see cref="WriteTextPart"/> neither. The inner SELECT names each value, which keeps it from
    /// being written twice.
    /// </summary>
    /// <param name="writeText">Writes the text.</param>
    /// <param name="writeStart">
    /// Writes the first place to take, from 1, as a whole number. Each call can add a parameter, so call these in the order
    /// of the SQL, once for each time it is there.
    /// </param>
    /// <param name="writeLength">Writes how many places to take, as a whole number. It is null for all that follow.</param>
    /// <returns>The SQL.</returns>
    public virtual string WriteSubstring(Func<string> writeText, Func<string> writeStart, Func<string>? writeLength)
    {
        const string Start = "CASE WHEN r.b < 1 THEN 1 ELSE r.b END";
        const string Length = "CASE WHEN r.n < 1 THEN 0 WHEN r.b >= 1 THEN r.n WHEN r.n + r.b > 1 THEN r.n + r.b - 1 ELSE 0 END";
        ArgumentNullException.ThrowIfNull(writeText);
        ArgumentNullException.ThrowIfNull(writeStart);
        return writeLength is null
            ? $"(SELECT {WriteTextPart("r.t", Start, null)} FROM (SELECT {writeText()} AS t, {writeStart()} AS b{OneRow}){BeforeTableAlias}r)"
            : $"(SELECT {WriteTextPart("r.t", Start, Length)} FROM (SELECT {writeText()} AS t, {writeStart()} AS b, {writeLength()} AS n{OneRow}){BeforeTableAlias}r)";
    }

    /// <summary>Writes a part of a text that starts at 1 or later, and is not shorter than nothing.</summary>
    /// <param name="text">The text, already written as SQL.</param>
    /// <param name="start">The first place, already written as SQL. It can be after the end.</param>
    /// <param name="length">How many places, already written as SQL, or null for all that follow. It can be more than there are.</param>
    /// <returns>The SQL.</returns>
    protected virtual string WriteTextPart(string text, string start, string? length) =>
        length is null ? $"SUBSTR({text}, {start})" : $"SUBSTR({text}, {start}, {length})";

    /// <summary>Writes a number without its sign.</summary>
    /// <param name="number">The number, already written as SQL.</param>
    /// <returns>The SQL.</returns>
    public virtual string WriteAbsolute(string number) => $"ABS({number})";

    /// <summary>
    /// Writes the nearest number without a fraction, and the larger one of two that are equally near. SQL's own ROUND
    /// would make -3 of -2.5, and in some databases 2 of 2.5.
    /// </summary>
    /// <param name="number">The number, already written as SQL.</param>
    /// <returns>The SQL.</returns>
    public virtual string WriteRounded(string number) =>
        $"(SELECT FLOOR(r.v) + CASE WHEN r.v - FLOOR(r.v) >= 0.5 THEN 1 ELSE 0 END FROM (SELECT {number} AS v{OneRow}){BeforeTableAlias}r)";

    /// <summary>Writes the year, month or day of a date, as any kind of number.</summary>
    /// <param name="date">The date, already written as SQL. It can have a time, and it can be a text.</param>
    /// <param name="part">Which part.</param>
    /// <returns>The SQL.</returns>
    public abstract string WriteDatePart(string date, DatePart part);

    /// <summary>Writes texts one after another.</summary>
    /// <param name="texts">The texts, already written as SQL.</param>
    /// <returns>The SQL.</returns>
    public virtual string WriteJoinedText(IReadOnlyList<string> texts) => $"({string.Join(" || ", texts)})";

    /// <summary>
    /// Writes a text in which every place of another one is replaced. Capitals and small letters must differ.
    /// </summary>
    /// <param name="writeText">Writes the text.</param>
    /// <param name="writePattern">Writes what to replace, which is not empty.</param>
    /// <param name="writeReplacement">
    /// Writes what to put there. Each call can add a parameter, so call these in the order of the SQL, once for each time it
    /// is there.
    /// </param>
    /// <returns>The SQL.</returns>
    public virtual string WriteReplacedText(Func<string> writeText, Func<string> writePattern, Func<string> writeReplacement)
    {
        ArgumentNullException.ThrowIfNull(writeText);
        ArgumentNullException.ThrowIfNull(writePattern);
        ArgumentNullException.ThrowIfNull(writeReplacement);
        return $"REPLACE({writeText()}, {writePattern()}, {writeReplacement()})";
    }

    /// <summary>Writes the condition of <see cref="IsWholeNumber"/>. It must be exact for every number.</summary>
    /// <param name="writeNumber">Writes the number. Each call can add a parameter, so call it once for each time it is there.</param>
    /// <returns>The SQL of a condition.</returns>
    public virtual string WriteIsWholeNumber(Func<string> writeNumber)
    {
        ArgumentNullException.ThrowIfNull(writeNumber);
        return $"FLOOR({writeNumber()}) = {writeNumber()}";
    }

    /// <summary>Writes the condition of <see cref="IsNumberText"/>.</summary>
    /// <param name="writeText">Writes the text. Each call can add a parameter, so call it once for each time it is there.</param>
    /// <param name="kind">Whole or exact.</param>
    /// <returns>The SQL of a condition.</returns>
    /// <exception cref="DatabaseException">This database cannot do it rightly.</exception>
    public virtual string WriteIsNumberText(Func<string> writeText, NumberKind kind) => throw CannotConvertTexts(kind);

    /// <summary>Writes the number of a text for which <see cref="WriteIsNumberText"/> holds. It is asked only for those.</summary>
    /// <param name="writeText">Writes the text. Each call can add a parameter, so call it once for each time it is there.</param>
    /// <param name="kind">Whole or exact.</param>
    /// <returns>The SQL.</returns>
    /// <exception cref="DatabaseException">This database cannot do it rightly.</exception>
    public virtual string WriteTextNumber(Func<string> writeText, NumberKind kind) => throw CannotConvertTexts(kind);

    private static DatabaseException CannotConvertTexts(NumberKind kind) =>
        new($"ScOWL cannot convert a text from the database to {(kind == NumberKind.Whole ? "xsd:integer" : "xsd:decimal")} with this database yet.");

    /// <summary>Writes the condition that a text contains another one, in which capitals and small letters differ.</summary>
    /// <param name="place">Where the other text must be.</param>
    /// <param name="writeWhole">Writes the text to look in.</param>
    /// <param name="writePart">
    /// Writes the text to look for. Each call can add a parameter, so call both of these in the order of the SQL, once for
    /// each time it is there.
    /// </param>
    /// <returns>The SQL.</returns>
    public abstract string WriteTextMatch(TextPlace place, Func<string> writeWhole, Func<string> writePart);

    /// <summary>Writes the direction to sort in. Null is smaller than every value.</summary>
    /// <param name="isDescending">Whether the largest comes first.</param>
    /// <returns>The SQL to put after what is sorted by, starting with a space unless it is empty.</returns>
    public virtual string WriteDirection(bool isDescending) => isDescending ? " DESC" : string.Empty;

    /// <summary>Writes the count of all rows in a group, wide enough for any table.</summary>
    /// <returns>The SQL.</returns>
    public abstract string WriteRowCount();

    /// <summary>Writes a calculation over a group.</summary>
    /// <param name="function">The calculation. See <see cref="AggregateFunction"/> for what each must give.</param>
    /// <param name="column">The column, already written as SQL.</param>
    /// <param name="isDistinct">Whether equal values count once.</param>
    /// <returns>The SQL.</returns>
    public abstract string WriteAggregate(AggregateFunction function, string column, bool isDistinct);

    /// <summary>Writes the clause that skips rows and limits them. It follows an ORDER BY.</summary>
    /// <param name="offset">How many rows to skip.</param>
    /// <param name="limit">The most rows to return, or null for all of them.</param>
    /// <returns>The clause.</returns>
    public abstract string WritePaging(long offset, long? limit);
}
