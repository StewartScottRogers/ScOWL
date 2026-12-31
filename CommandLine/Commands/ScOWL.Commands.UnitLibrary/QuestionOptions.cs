namespace ScOWL.Commands;

/// <summary>The options that give a question.</summary>
internal static class QuestionOptions
{
    internal const string QueryOption = "--query";
    internal const string QueryFileOption = "--query-file";

    internal static string Read(CommandOptions options, IFileSource files)
    {
        string? query = options.Optional(QueryOption);
        string? path = options.Optional(QueryFileOption);
        switch (query, path)
        {
            case (string text, null):
                return text;
            case (null, string file):
                using (TextReader reader = files.Open(file))
                {
                    return reader.ReadToEnd();
                }

            default:
                throw new UsageException($"give either {QueryOption} or {QueryFileOption}.");
        }
    }
}
