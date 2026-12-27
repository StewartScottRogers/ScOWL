using ScOWL.Nest;

Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
NestRepository repository = NestRepository.Find();

// The launcher builds only once, so after a pull the program can be older than its source.
DateTime built = File.GetLastWriteTimeUtc(typeof(NestRepository).Assembly.Location);
string source = Path.Combine(repository.Root, "Tool", "ScOWL.Nest.UnitLibrary");
if (Directory.EnumerateFiles(source, "*.cs").Any(file => File.GetLastWriteTimeUtc(file) > built))
{
    await Console.Error.WriteLineAsync("Warning: this program is older than its source. Run: dotnet build Tool/ScOWL.Nest.Console -c Release");
}

return await new NestCommands(repository, Console.Out, Console.Error).RunAsync(args);
