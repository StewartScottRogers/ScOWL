namespace ScOWL.Databases.MySql;

/// <summary>The sorts of value that MySQL would compare in a way that nobody means.</summary>
internal enum ColumnType
{
    /// <summary>Anything else.</summary>
    Other,

    /// <summary>A whole number of any size.</summary>
    WholeNumber,

    /// <summary>Any other number.</summary>
    Number,

    /// <summary>A text.</summary>
    Text,

    /// <summary>A date, with or without a time.</summary>
    Moment,

    /// <summary>True or false.</summary>
    Truth,
}
