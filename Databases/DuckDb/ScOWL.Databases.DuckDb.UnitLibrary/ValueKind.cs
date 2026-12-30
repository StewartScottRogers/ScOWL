namespace ScOWL.Databases.DuckDb;

/// <summary>The types of value that ScOWL reads itself, with DuckDB's own numbers. DuckDB makes a text of any other.</summary>
internal enum ValueKind
{
    /// <summary>DuckDB cannot say yet.</summary>
    Unknown = 0,

    /// <summary>True or false.</summary>
    Truth = 1,

    /// <summary>A whole number of 8 bits.</summary>
    Int8 = 2,

    /// <summary>A whole number of 16 bits.</summary>
    Int16 = 3,

    /// <summary>A whole number of 32 bits.</summary>
    Int32 = 4,

    /// <summary>A whole number of 64 bits.</summary>
    Int64 = 5,

    /// <summary>A whole number of 8 bits, never below zero.</summary>
    UInt8 = 6,

    /// <summary>A whole number of 16 bits, never below zero.</summary>
    UInt16 = 7,

    /// <summary>A whole number of 32 bits, never below zero.</summary>
    UInt32 = 8,

    /// <summary>A whole number of 64 bits, never below zero.</summary>
    UInt64 = 9,

    /// <summary>A real number of 32 bits.</summary>
    Single = 10,

    /// <summary>A real number of 64 bits.</summary>
    Double = 11,

    /// <summary>A date and time, in microseconds since 1970.</summary>
    Moment = 12,

    /// <summary>A date, in days since 1970.</summary>
    Date = 13,

    /// <summary>A whole number of 128 bits. Every sum of whole numbers is one.</summary>
    Int128 = 16,

    /// <summary>A text.</summary>
    Text = 17,

    /// <summary>Bytes.</summary>
    Bytes = 18,

    /// <summary>An exact number, kept as a whole number and the place of its point.</summary>
    Exact = 19,

    /// <summary>A date and time in whole seconds.</summary>
    MomentInSeconds = 20,

    /// <summary>A date and time in milliseconds.</summary>
    MomentInMilliseconds = 21,

    /// <summary>A date and time in nanoseconds.</summary>
    MomentInNanoseconds = 22,

    /// <summary>A date and time in UTC, in microseconds since 1970.</summary>
    MomentInUtc = 31,
}
