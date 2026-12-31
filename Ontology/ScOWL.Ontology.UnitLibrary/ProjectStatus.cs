namespace ScOWL.Ontology;

/// <summary>Says how far along ScOWL is.</summary>
public static class ProjectStatus
{
    /// <summary>Gets the message that <c>scowl status</c> prints.</summary>
    public static string Message { get; } = "ScOWL is an early version. It reads Turtle, RDF/XML and OWL/XML files and answers a small part of SPARQL from SQL Server, PostgreSQL, MySQL, MariaDB, Oracle, Firebird, DuckDB and SQLite, read-only.";
}
