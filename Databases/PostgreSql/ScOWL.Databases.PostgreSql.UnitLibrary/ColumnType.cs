namespace ScOWL.Databases.PostgreSql;

/// <summary>The sorts of value that keys are made of. All but the numbers with a fraction have one way to write a value as text.</summary>
internal enum ColumnType
{
    /// <summary>Anything else.</summary>
    Other,

    /// <summary>A whole number of any size.</summary>
    WholeNumber,

    /// <summary>A number that can have a fraction.</summary>
    Number,

    /// <summary>A text.</summary>
    Text,

    /// <summary>A UUID.</summary>
    Uuid,
}
