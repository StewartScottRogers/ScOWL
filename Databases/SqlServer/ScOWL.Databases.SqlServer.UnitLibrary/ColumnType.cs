namespace ScOWL.Databases.SqlServer;

/// <summary>What sort of value a column holds, as far as it matters for comparing it with a text.</summary>
internal enum ColumnType
{
    /// <summary>Anything else.</summary>
    Other,

    /// <summary>Texts.</summary>
    Text,

    /// <summary>Whole numbers.</summary>
    WholeNumber,

    /// <summary>Numbers that can have a fraction.</summary>
    Number,

    /// <summary>GUIDs.</summary>
    Identifier,

    /// <summary>True or false.</summary>
    Truth,

    /// <summary>Dates, with or without a time.</summary>
    Moment,
}
