namespace ScOWL.Mapping;

/// <summary>Statements of one kind that ScOWL reads but does not use, so that an answer can miss something.</summary>
/// <param name="Kind">What they say, such as "symmetric properties (owl:SymmetricProperty)".</param>
/// <param name="Count">How many there are.</param>
/// <param name="FirstAbout">What the first one is about.</param>
/// <param name="FirstOrigin">The file and line of the first one.</param>
public sealed record UnusedStatements(string Kind, int Count, string FirstAbout, string FirstOrigin)
{
    /// <summary>Gets a sentence for people that says all of this.</summary>
    public string Message =>
        $"ScOWL does not use {Kind}, so an answer can miss something. The ontology files have {Count}. The first is about {FirstAbout}, in {FirstOrigin}.";
}
