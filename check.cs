// Checks this repository: `dotnet run check.cs`. AGENTS.md says what it does and how to use it.
//   dotnet run check.cs                         the rules, then every ontology on its real database (needs Docker)
//   dotnet run check.cs rules                   only the rules: seconds, no Docker
//   dotnet run check.cs adventureworks          the rules, then one ontology
//   dotnet run check.cs [...] --scowl <folder>  with another checkout of ScOWL. --nest <folder> does the same for ScOWL-Nest
#:property PublishAot=false
#:property TreatWarningsAsErrors=true

using System.Diagnostics;
using System.Text;
using System.Text.Json;

const string Purpose = "**Purpose: ScOWL-Wisdom says what the well-known databases in Nest mean, as ontology text files. It holds no data and starts no databases.**";
const int LargestFile = 1024 * 1024;

// Where a file belongs when it is not here.
Dictionary<string, string> misplaced = new(StringComparer.OrdinalIgnoreCase)
{
    [".bak"] = "ScOWL-Nest", [".mdf"] = "ScOWL-Nest", [".ldf"] = "ScOWL-Nest", [".sqlite"] = "ScOWL-Nest", [".db"] = "ScOWL-Nest",
    [".sql"] = "ScOWL-Nest", [".jsonl"] = "ScOWL-Nest", [".dockerfile"] = "ScOWL-Nest",
};

Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
string root = FindRoot();
List<string> problems = [];
List<string> names = [];
Dictionary<string, string> tools = new() { ["ScOWL"] = "", ["ScOWL-Nest"] = "" };
for (int index = 0; index < args.Length; index++)
{
    switch (args[index])
    {
        case "--scowl" when index + 1 < args.Length: tools["ScOWL"] = Path.GetFullPath(args[++index]); break;
        case "--nest" when index + 1 < args.Length: tools["ScOWL-Nest"] = Path.GetFullPath(args[++index]); break;
        default: names.Add(args[index]); break;
    }
}

string[] all = [.. Directory.GetDirectories(Path.Combine(root, "Ontologies")).Select(folder => Path.GetFileName(folder)).Order(StringComparer.Ordinal)];
if (names.FirstOrDefault(name => name != "rules" && !all.Contains(name)) is { } unknown)
{
    Console.Error.WriteLine($"There is no ontology {unknown}. Use one of: rules, {string.Join(", ", all)}.");
    return 2;
}

CheckRules();
if (!names.Contains("rules"))
{
    CheckOnDatabases([.. all.Where(name => names.Count == 0 || names.Contains(name))]);
}

foreach (string problem in problems)
{
    Console.WriteLine($"WRONG  {problem}");
}

Console.WriteLine(problems.Count == 0 ? "All right." : $"{problems.Count} wrong.");
return problems.Count == 0 ? 0 : 1;

void CheckRules()
{
    string[] agents = File.ReadAllLines(Path.Combine(root, "AGENTS.md"));
    Require(agents.Length > 2 && agents[2] == Purpose, "AGENTS.md: line 3 is not the purpose. It is Stewart's: do not change it, here or there, without asking.");
    Require(File.ReadAllText(Path.Combine(root, "CLAUDE.md")).Trim() == "@AGENTS.md", "CLAUDE.md must hold only @AGENTS.md, so that Claude Code reads the rules.");

    // Files that git does not know yet count as well, so this fails before the commit.
    foreach (string file in Run("git", ["-c", "core.quotePath=false", "ls-files", "--cached", "--others", "--exclude-standard"]).Output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
    {
        FileInfo info = new(Path.Combine(root, file));
        string kind = info.Name == "Dockerfile" ? ".dockerfile" : info.Extension;
        Require(!misplaced.TryGetValue(kind, out string? place), $"{file} belongs in {place}. This repository holds only ontologies and questions.");
        Require(!info.Exists || info.Length <= LargestFile, $"{file} is over 1 MB. Ontologies here are written to be read whole.");
    }

    foreach (string name in all)
    {
        string folder = Path.Combine(root, "Ontologies", name);
        Require(File.Exists(Path.Combine(folder, "README.md")), $"{name}: README.md is missing.");
        Require(File.Exists(Path.Combine(folder, "database.txt")), $"{name}: database.txt is missing. It names the databases in ScOWL-Nest, one on each line, such as sqlserver/{name}.");
        Require(Directory.Exists(Path.Combine(folder, "ontology")) && Directory.GetFiles(Path.Combine(folder, "ontology"), "*.ttl").Length > 0, $"{name}: ontology/ has no .ttl file.");
        string[] questions = Questions(name);
        Require(questions.Length > 0, $"{name}: questions/ has no .rq file.");
        foreach (string question in questions)
        {
            Require(File.Exists(Path.ChangeExtension(question, ".csv")), $"{name}: {Path.GetFileNameWithoutExtension(question)} has no expected answer (.csv).");
        }
    }

    Console.WriteLine("rules  checked");
}

void CheckOnDatabases(string[] chosen)
{
    if (chosen.Any(name => !File.Exists(Path.Combine(root, "Ontologies", name, "database.txt"))))
    {
        return;
    }

    string scowl = Path.Combine(GetTool("ScOWL"), "Hosts", "ScOWL", "ScOWL.Console");
    Must("build ScOWL", Run("dotnet", ["build", scowl, "-c", "Release", "-v", "quiet", "--nologo"]));
    string scowlProgram = Path.Combine(scowl, "bin", "Release", "net10.0", "scowl.dll");
    string nest = Path.Combine(GetTool("ScOWL-Nest"), "Tool", "ScOWL.Nest.Console");
    Must("build ScOWL-Nest", Run("dotnet", ["build", nest, "-c", "Release", "-v", "quiet", "--nologo"]));
    string nestProgram = Path.Combine(nest, "bin", "Release", "net10.0", "scowl-nest.dll");

    // Every question is asked on every database that the ontology names.
    (string Name, string Database)[] pairs = [.. chosen.SelectMany(name => File.ReadAllLines(Path.Combine(root, "Ontologies", name, "database.txt")).Where(line => line.Trim().Length > 0).Select(line => (name, line.Trim())))];
    string[] databases = [.. pairs.Select(pair => pair.Database)];
    Console.WriteLine($"databases  preparing {string.Join(", ", databases)} (minutes the first time, then nothing)");
    Must("prepare the databases", Run("dotnet", [nestProgram, "prepare", .. databases]));

    // One ontology at a time, so that the memory needed does not grow with their number.
    foreach (IGrouping<string, (string Name, string Database)> ontology in pairs.GroupBy(pair => pair.Name))
    {
        string[] its = [.. ontology.Select(pair => pair.Database)];
        using JsonDocument set = JsonDocument.Parse(Must("start the databases", Run("dotnet", [nestProgram, "up", .. its, "--minutes", "15"])).Output);
        try
        {
            JsonElement started = set.RootElement.GetProperty("databases");
            for (int index = 0; index < its.Length; index++)
            {
                // ScOWL wants only the path of a SQLite file.
                JsonElement database = started[index];
                string connection = database.GetProperty("parts").TryGetProperty("file", out JsonElement file) ? file.GetString()! : database.GetProperty("connection").GetString()!;
                CheckOntology(ontology.Key, scowlProgram, its[index], connection);
            }
        }
        finally
        {
            Run("dotnet", [nestProgram, "down", set.RootElement.GetProperty("id").GetString()!]);
        }
    }
}

void CheckOntology(string name, string scowl, string database, string connection)
{
    string[] common = ["--ontology", Path.Combine(root, "Ontologies", name, "ontology"), "--database", ScowlName(database.Split('/')[0])];
    Outcome columns = Run("dotnet", [scowl, "check", .. common], connection);
    Require(columns.ExitCode == 0, $"{database}: scowl check: {columns.Output}{columns.Error}");
    foreach (string question in Questions(name))
    {
        string title = Path.GetFileNameWithoutExtension(question);
        Outcome asked = Run("dotnet", [scowl, "ask", .. common, "--query-file", question, "--format", "csv"], connection);
        string expected = Path.ChangeExtension(question, ".csv");
        if (asked.ExitCode != 0)
        {
            problems.Add($"{database}: {title}: {asked.Error}");
        }
        else if (!File.Exists(expected))
        {
            Console.WriteLine($"{database}  {title}: ScOWL answers this. Check it with plain SQL before you save it as {title}.csv:\n{asked.Output}");
        }
        else if (Normalise(File.ReadAllText(expected)) != Normalise(asked.Output))
        {
            problems.Add($"{database}: {title}: expected\n{File.ReadAllText(expected)}\nbut ScOWL answers\n{asked.Output}");
        }
        else
        {
            Console.WriteLine($"{database}  {title}: right");
        }
    }
}

// ScOWL-Nest and ScOWL call one engine by different names.
static string ScowlName(string engine) => engine == "postgres" ? "postgresql" : engine;

// Clones of its own, so this never builds inside a checkout that someone is working in.
string GetTool(string name)
{
    if (tools[name].Length > 0)
    {
        return tools[name];
    }

    string folder = Path.Combine(root, ".tools", name);
    Must($"get {name}", Directory.Exists(folder)
        ? Run("git", ["-C", folder, "pull", "--quiet", "--ff-only"])
        : Run("git", ["clone", "--quiet", "--depth", "1", $"https://github.com/StewartScottRogers/{name}.git", folder]));
    return folder;
}

string[] Questions(string name)
{
    string folder = Path.Combine(root, "Ontologies", name, "questions");
    return Directory.Exists(folder) ? [.. Directory.GetFiles(folder, "*.rq").Order(StringComparer.Ordinal)] : [];
}

void Require(bool isRight, string problem)
{
    if (!isRight)
    {
        problems.Add(problem);
    }
}

Outcome Must(string what, Outcome outcome)
{
    if (outcome.ExitCode != 0)
    {
        Console.Error.WriteLine($"Could not {what}:\n{outcome.Output}{outcome.Error}");
        Environment.Exit(1);
    }

    return outcome;
}

Outcome Run(string program, string[] arguments, string? connection = null)
{
    ProcessStartInfo start = new(program, arguments)
    {
        WorkingDirectory = root,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        StandardOutputEncoding = Encoding.UTF8,
        StandardErrorEncoding = Encoding.UTF8,
    };
    if (connection is not null)
    {
        start.Environment["SCOWL_CONNECTION"] = connection;
    }

    using Process process = Process.Start(start)!;
    Task<string> error = process.StandardError.ReadToEndAsync();
    string output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    return new Outcome(process.ExitCode, output, error.Result);
}

static string Normalise(string text) => text.ReplaceLineEndings("\n").TrimEnd('\n');

static string FindRoot()
{
    for (DirectoryInfo? folder = new(Environment.CurrentDirectory); folder is not null; folder = folder.Parent)
    {
        if (Directory.Exists(Path.Combine(folder.FullName, "Ontologies")))
        {
            return folder.FullName;
        }
    }

    Console.Error.WriteLine("Run this inside a checkout of ScOWL-Wisdom.");
    Environment.Exit(2);
    return "";
}

internal sealed record Outcome(int ExitCode, string Output, string Error);
