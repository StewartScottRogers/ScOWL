namespace ScOWL.Databases.Firebird;

/// <summary>What sort of value a column holds.</summary>
internal enum ColumnType
{
    /// <summary>Anything else, or not known.</summary>
    Other,

    /// <summary>A whole number.</summary>
    WholeNumber,

    /// <summary>An exact number with a fraction.</summary>
    ExactNumber,

    /// <summary>A real number.</summary>
    RealNumber,

    /// <summary>A text.</summary>
    Text,

    /// <summary>Bytes of any length.</summary>
    LongBytes,

    /// <summary>True or false.</summary>
    Truth,

    /// <summary>A date, a date and time, or one in UTC.</summary>
    Moment,
}
