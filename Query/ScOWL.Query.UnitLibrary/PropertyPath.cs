namespace ScOWL.Query;

/// <summary>A path of properties between two things, as it is read. The question keeps only what it is rewritten into.</summary>
internal abstract record PropertyPath
{
    /// <summary>Gets how many properties the path names.</summary>
    internal abstract int Length { get; }
}

/// <summary>One property.</summary>
internal sealed record PathLink(string Property) : PropertyPath
{
    internal override int Length => 1;
}

/// <summary>A path followed from its end to its start, <c>^</c>.</summary>
internal sealed record PathBackwards(PropertyPath Path) : PropertyPath
{
    internal override int Length => Path.Length;
}

/// <summary>Paths followed one after the other, <c>/</c>.</summary>
internal sealed record PathSequence(IReadOnlyList<PropertyPath> Steps) : PropertyPath
{
    internal override int Length => Steps.Sum(step => step.Length);
}

/// <summary>Paths of which any can be followed, <c>|</c>.</summary>
internal sealed record PathChoice(IReadOnlyList<PropertyPath> Paths) : PropertyPath
{
    internal override int Length => Paths.Sum(path => path.Length);
}
