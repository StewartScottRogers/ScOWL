namespace ScOWL.Databases.Sqlite;

/// <summary>What a column is meant to hold. SQLite stores only numbers, texts and bytes, and keeps the rest as a note.</summary>
internal enum ColumnKind
{
    /// <summary>What SQLite stores is what it means.</summary>
    AsStored,

    /// <summary>Whole numbers.</summary>
    Whole,

    /// <summary>Exact numbers with a fraction.</summary>
    Exact,

    /// <summary>Numbers of 64 bits with a fraction.</summary>
    Real,

    /// <summary>True or false, stored as 1 or 0.</summary>
    Truth,

    /// <summary>Dates, stored as texts such as <c>2025-01-02</c>.</summary>
    Date,

    /// <summary>Dates with a time, stored as texts such as <c>2025-01-02 03:04:05</c>, with a space or a T between them.</summary>
    Moment,
}
