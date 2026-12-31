using ScOWL.Command.Abstractions;
using ScOWL.Foundation;
using ScOWL.Mapping;
using ScOWL.Ontology;
using ScOWL.Rdf;

namespace ScOWL.Commands;

/// <summary>A command that works on ontology files. It reads them, and reports problems in one way.</summary>
/// <param name="readers">The formats it can read.</param>
/// <param name="files">Where it reads files from.</param>
public abstract class OntologyCommand(IReadOnlyList<IRdfReader> readers, IFileSource files) : IScOWLCommand
{
    internal const string OntologyOption = "--ontology";

    /// <inheritdoc/>
    public abstract string Name { get; }

    /// <inheritdoc/>
    public abstract string Summary { get; }

    /// <summary>Gets the files.</summary>
    protected IFileSource Files { get; } = files;

    /// <inheritdoc/>
    public int Run(ScOWLInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        try
        {
            return RunOnOntology(invocation);
        }
        catch (UsageException exception)
        {
            invocation.Error.WriteLine($"scowl {Name}: {exception.Message}");
            return ScOWLExitCodes.UsageError;
        }
        catch (ScOWLException exception)
        {
            invocation.Error.WriteLine($"scowl {Name}: {exception.Message}");
            return ScOWLExitCodes.Failure;
        }
    }

    /// <summary>Does the command's work.</summary>
    /// <param name="invocation">The arguments and streams.</param>
    /// <returns>The exit code.</returns>
    protected abstract int RunOnOntology(ScOWLInvocation invocation);

    /// <summary>Reads and merges ontology files, and warns about the statements in them that are not used.</summary>
    /// <param name="paths">Files and folders.</param>
    /// <param name="error">Where the warnings go.</param>
    /// <returns>What they mean, and where it is in the tables.</returns>
    protected (OntologyModel Ontology, DatabaseMapping Mapping) Load(IReadOnlyList<string> paths, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(error);
        if (paths.Count == 0)
        {
            throw new UsageException($"{OntologyOption} is missing. Give it once for each file or folder.");
        }

        string[] extensions = readers.SelectMany(reader => reader.FileExtensions).ToArray();
        OntologySource[] sources = paths
            .SelectMany(path => Files.List(path, extensions))
            .Distinct(StringComparer.Ordinal)
            .Select(path => new OntologySource(path, Files.BaseIriOf(path), () => Files.Open(path)))
            .ToArray();
        if (sources.Length == 0)
        {
            throw new ScOWLException($"There are no ontology files in {string.Join(", ", paths)}.");
        }

        OntologyGraph graph = OntologyGraph.Load(sources, readers);
        OntologyModel ontology = OntologyModel.Build(graph);
        DatabaseMapping mapping = R2rmlReader.Read(graph);
        foreach (UnusedStatements unused in new UnusedStatementFinder(graph, ontology, mapping).Find())
        {
            error.WriteLine($"scowl {Name}: warning: {unused.Message}");
        }

        return (ontology, mapping);
    }
}
