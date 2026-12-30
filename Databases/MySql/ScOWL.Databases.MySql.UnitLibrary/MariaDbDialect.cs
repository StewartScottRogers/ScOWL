namespace ScOWL.Databases.MySql;

/// <summary>What MariaDB writes in its own way. An inner SELECT in its FROM cannot see the tables outside it.</summary>
internal sealed class MariaDbDialect(ColumnTypes types) : MySqlDialect(types)
{
    // A part that starts before the first character loses as many places as it starts too early. As a
    // decimal, 1.0 leaves room for the largest whole numbers.
    public override string WriteSubstring(Func<string> writeText, Func<string> writeStart, Func<string>? writeLength) => writeLength is null
        ? $"SUBSTR({writeText()}, GREATEST({writeStart()}, 1))"
        : $"SUBSTR({writeText()}, GREATEST({writeStart()}, 1), GREATEST({writeLength()} + (LEAST({writeStart()}, 1) - 1.0), 0))";

    // Half of a whole number is whole, or exactly between two whole numbers.
    public override string WriteRounded(string number) => $"CEILING(FLOOR({number} * 2) / 2)";
}
