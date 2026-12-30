namespace ScOWL.Databases.Oracle;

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

    /// <summary>A text of up to some thousands of bytes.</summary>
    Text,

    /// <summary>A text that Oracle fills up with spaces.</summary>
    PaddedText,

    /// <summary>A text of any length, which Oracle cannot compare.</summary>
    LongText,

    /// <summary>True or false.</summary>
    Truth,

    /// <summary>A date, which in Oracle always has a time too.</summary>
    Day,

    /// <summary>A date and time.</summary>
    Moment,

    /// <summary>A date and time with an offset.</summary>
    MomentWithOffset,
}
