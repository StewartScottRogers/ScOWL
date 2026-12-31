using ScOWL.Foundation;

namespace ScOWL.Commands;

/// <summary>Reads files from the disk.</summary>
public sealed class DiskFileSource : IFileSource
{
    /// <inheritdoc/>
    public IReadOnlyList<string> List(string path, IReadOnlyList<string> extensions)
    {
        if (!Directory.Exists(path))
        {
            return File.Exists(path) ? [path] : throw new ScOWLException($"There is no file or folder called {path}.");
        }

        return Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
            .Where(file => extensions.Contains(Path.GetExtension(file).ToLowerInvariant()))
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    /// <inheritdoc/>
    public TextReader Open(string path)
    {
        try
        {
            return new StreamReader(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ScOWLException($"Cannot read {path}: {exception.Message}", exception);
        }
    }

    /// <inheritdoc/>
    public string BaseIriOf(string path) => new Uri(Path.GetFullPath(path)).AbsoluteUri;
}
