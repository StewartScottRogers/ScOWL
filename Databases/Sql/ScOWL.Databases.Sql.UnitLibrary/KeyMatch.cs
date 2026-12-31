namespace ScOWL.Databases.Sql;

/// <summary>How to find the rows whose column has the text of an IRI.</summary>
public enum KeyMatch
{
    /// <summary>The database's own comparison finds exactly them.</summary>
    ByValue,

    /// <summary>The database's own comparison can find more, such as "a" for "A". They are also compared letter by letter.</summary>
    ByLetter,

    /// <summary>There are none. ScOWL never writes a value of this column so: 01 and 1.0 are not how it writes 1.</summary>
    Never,
}
