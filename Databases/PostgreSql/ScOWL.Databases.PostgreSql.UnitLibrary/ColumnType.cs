namespace ScOWL.Databases.PostgreSql;

/// <summary>The sorts of value that keys are made of. Each has one way to write a value as text.</summary>
internal enum ColumnType
{
    /// <summary>Anything else.</summary>
    Other,

    /// <summary>A whole number of any size.</summary>
    WholeNumber,

    /// <summary>A text.</summary>
    Text,

    /// <summary>A UUID.</summary>
    Uuid,
}
