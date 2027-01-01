using System.Globalization;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sqlite;

/// <summary>Knows what each column of a database is meant to hold, from the type it was created with.</summary>
internal sealed class ColumnKinds
{
    private readonly Dictionary<(string Table, string Column), ColumnKind> _kinds = [];
    private readonly HashSet<(string Table, string Column)> _texts = [];

    internal ColumnKinds(IEnumerable<DatabaseColumn> columns)
    {
        foreach (DatabaseColumn column in columns)
        {
            _kinds[KeyOf(column.Table, column.Name)] = KindOf(column.DataType);
            if (IsText(column.DataType))
            {
                _texts.Add(KeyOf(column.Table, column.Name));
            }
        }
    }

    internal ColumnKind Find(TableName table, string column) => _kinds.GetValueOrDefault(KeyOf(table, column));

    internal bool HoldsTexts(TableName table, string column) => _texts.Contains(KeyOf(table, column));

    // SQLite's own rule for which columns keep what they get as a text.
    private static bool IsText(string dataType)
    {
        string name = dataType.ToUpperInvariant();
        return !name.Contains("INT", StringComparison.Ordinal)
            && (name.Contains("CHAR", StringComparison.Ordinal) || name.Contains("CLOB", StringComparison.Ordinal) || name.Contains("TEXT", StringComparison.Ordinal));
    }

    internal static ColumnKind KindOf(string dataType)
    {
        string name = dataType.Split('(')[0].Trim().ToUpperInvariant();
        return name switch
        {
            "BOOLEAN" or "BOOL" or "BIT" => ColumnKind.Truth,
            "DATE" => ColumnKind.Date,
            "DATETIME" or "DATETIME2" or "TIMESTAMP" => ColumnKind.Moment,
            "DECIMAL" or "NUMERIC" or "MONEY" => ColumnKind.Exact,
            _ when name.Contains("INT", StringComparison.Ordinal) => ColumnKind.Whole,
            _ when name.Contains("REAL", StringComparison.Ordinal) || name.Contains("FLOA", StringComparison.Ordinal) || name.Contains("DOUB", StringComparison.Ordinal) => ColumnKind.Real,
            _ => ColumnKind.AsStored,
        };
    }

    /// <summary>Gives a stored value its meaning. A value that does not fit the column's kind stays as it is.</summary>
    internal static object? Convert(object? stored, ColumnKind kind) => (kind, stored) switch
    {
        (ColumnKind.Truth, long number) => number != 0,
        (ColumnKind.Exact, long number) => (decimal)number,
        (ColumnKind.Exact, double number) when Math.Abs(number) < (double)decimal.MaxValue => (decimal)number,
        (ColumnKind.Date, string text) when DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date) => date,
        (ColumnKind.Moment, string text) => ReadMoment(text),
        _ => stored,
    };

    // For a text with an offset, DateTime would give the local time of this computer. Only DateTimeOffset keeps the offset.
    private static object ReadMoment(string text)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        if (!DateTime.TryParse(text, culture, DateTimeStyles.RoundtripKind, out DateTime moment))
        {
            return text;
        }

        bool hasOffset = moment.Kind != DateTimeKind.Unspecified;
        // Without the cast, C# would turn the other one into a DateTimeOffset too.
        return hasOffset && DateTimeOffset.TryParse(text, culture, DateTimeStyles.None, out DateTimeOffset exact) ? (object)exact : moment;
    }

    private static (string, string) KeyOf(TableName table, string column) =>
        (table.Name.ToUpperInvariant(), column.ToUpperInvariant());
}
