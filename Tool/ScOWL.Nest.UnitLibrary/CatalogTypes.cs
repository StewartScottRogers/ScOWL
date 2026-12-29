namespace ScOWL.Nest;

/// <summary>Turns a type of tables.json into an engine's name for it.</summary>
internal static class CatalogTypes
{
    /// <summary>Gives the engine's name.</summary>
    /// <param name="names">The name for each of our types, with {0} where the size goes.</param>
    /// <param name="type">Our type, such as text(20).</param>
    /// <returns>The name, such as character varying(20).</returns>
    public static string Fill(IReadOnlyDictionary<string, string> names, string type)
    {
        int size = type.IndexOf('(', StringComparison.Ordinal);
        string name = size < 0 ? type : type[..size];
        return names[name].Replace("{0}", size < 0 ? string.Empty : type[size..], StringComparison.Ordinal);
    }
}
