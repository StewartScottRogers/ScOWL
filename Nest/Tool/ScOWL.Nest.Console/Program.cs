using ScOWL.Nest;

Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
// The launcher builds only once, so after a pull the program can be older than its source. A download has no source.
DateTime built = File.GetLastWriteTimeUtc(Path.Combine(AppContext.BaseDirectory, "ScOWL.Nest.UnitLibrary.dll"));
bool IsStale()
{
    try
    {
        string source = Path.Combine(NestRepository.Find().Root, "Tool", "ScOWL.Nest.UnitLibrary");
        return Directory.Exists(source) && Directory.EnumerateFiles(source, "*.cs").Any(file => File.GetLastWriteTimeUtc(file) > built);
    }
    catch (NestException)
    {
        return false; // Not in a checkout: starting the commands says so.
    }
}

string? rebuild = IsStale() ? "Run: dotnet build Tool/ScOWL.Nest.Console -c Release" : null;
return await NestCommands.StartAsync(NestRepository.Find, args, Console.Out, Console.Error, rebuild);
