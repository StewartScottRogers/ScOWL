namespace ScOWL.Databases.DuckDb;

/// <summary>What sort of value a column holds, as far as comparing it needs to know.</summary>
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

    /// <summary>A date, or a date and time without an offset.</summary>
    Moment,

    /// <summary>A date and time in UTC.</summary>
    MomentInUtc,
}
