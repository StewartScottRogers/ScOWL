using ScOWL.Foundation;

namespace ScOWL.Commands;

/// <summary>Where commands read files from.</summary>
public interface IFileSource
{
    /// <summary>Lists the files that a path stands for: the file itself, or the files with the given endings in a folder and the folders in it.</summary>
    /// <param name="path">The file or folder.</param>
    /// <param name="extensions">The file name endings to look for in a folder.</param>
    /// <returns>The files, in order of name.</returns>
    /// <exception cref="ScOWLException">There is no such file or folder.</exception>
    IReadOnlyList<string> List(string path, IReadOnlyList<string> extensions);

    /// <summary>Opens a file.</summary>
    /// <param name="path">The file.</param>
    /// <returns>Its text.</returns>
    TextReader Open(string path);

    /// <summary>Gets the IRI that the relative IRIs in a file start from.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The IRI.</returns>
    string BaseIriOf(string path);
}
