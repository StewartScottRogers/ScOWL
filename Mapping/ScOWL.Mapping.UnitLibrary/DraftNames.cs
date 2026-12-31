namespace ScOWL.Mapping;

/// <summary>Makes names that Turtle and SPARQL take without any escaping, and never the same one twice.</summary>
internal sealed class DraftNames
{
    private readonly HashSet<string> _taken = [];

    internal string Add(string name)
    {
        string plain = string.Concat(name.Select(character => IsPlain(character) ? character : '_'));
        string free = plain;
        for (int number = 2; !_taken.Add(free); number++)
        {
            free = $"{plain}_{number}";
        }

        return free;
    }

    // Turtle takes the letters of nearly every language, but not signs such as the superscript a, which come before the letter A with an accent.
    private static bool IsPlain(char character) =>
        char.IsAsciiLetterOrDigit(character) || (character >= '\u00C0' && char.IsLetterOrDigit(character));
}
