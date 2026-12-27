namespace ScOWL.Databases.PostgreSql;

/// <summary>How a connection is encrypted. The names are PostgreSQL's own.</summary>
internal enum Encryption
{
    /// <summary>Encrypt if the server can. PostgreSQL's own programs do this too, unless told otherwise.</summary>
    Prefer,

    /// <summary>Never encrypt.</summary>
    Disable,

    /// <summary>Encrypt or fail, but trust any certificate.</summary>
    Require,

    /// <summary>Encrypt, and make sure that the certificate is valid and names this server.</summary>
    VerifyFull,
}
