namespace ScOWL.Databases.Firebird;

/// <summary>The types of value that Firebird sends, with its own numbers.</summary>
internal enum ValueType
{
    /// <summary>A text or bytes of a fixed length.</summary>
    Fixed = 452,

    /// <summary>A text or bytes.</summary>
    Varying = 448,

    /// <summary>A real number of 64 bits.</summary>
    Double = 480,

    /// <summary>A real number of 32 bits.</summary>
    Single = 482,

    /// <summary>A whole number of 32 bits, or an exact one kept as such.</summary>
    Int32 = 496,

    /// <summary>A whole number of 16 bits, or an exact one kept as such.</summary>
    Int16 = 500,

    /// <summary>A date and time.</summary>
    Moment = 510,

    /// <summary>Something long, of which only the number arrives.</summary>
    Blob = 520,

    /// <summary>A time.</summary>
    Time = 560,

    /// <summary>A date.</summary>
    Date = 570,

    /// <summary>A whole number of 64 bits, or an exact one kept as such.</summary>
    Int64 = 580,

    /// <summary>A whole number of 128 bits, or an exact one kept as such.</summary>
    Int128 = 32752,

    /// <summary>A date and time in UTC, with the number of a time zone.</summary>
    MomentInUtc = 32754,

    /// <summary>True or false.</summary>
    Truth = 32764,

    /// <summary>Nothing but NULL.</summary>
    Nothing = 32766,
}
