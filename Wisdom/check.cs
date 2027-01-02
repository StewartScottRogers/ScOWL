// Checks the rules of this repository: `dotnet run check.cs`. Seconds, no Docker. The tests in Tests/ check the ontologies on their databases.
#:property PublishAot=false
#:property TreatWarningsAsErrors=true

using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

const string Purpose = "**Purpose: ScOWL-Wisdom says what the well-known databases in Nest mean, as ontology text files, and tests them on those databases. It holds no data.**";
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
if (args is not ([] or ["rules"]))
{
    Console.Error.WriteLine("Use: dotnet run check.cs. The databases are checked with: dotnet test --solution Tests/Contracts.slnx");
    return 2;
}

string[] all = [.. Directory.GetDirectories(Path.Combine(root, "Ontologies")).Select(folder => Path.GetFileName(folder)).Order(StringComparer.Ordinal)];
string[] tests = [.. Directory.GetDirectories(Path.Combine(root, "Tests")).Select(folder => Path.GetFileName(folder).ToLowerInvariant())];
CheckRules();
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
        if (File.Exists(Path.Combine(folder, "database.txt")))
        {
            foreach (string database in File.ReadAllLines(Path.Combine(folder, "database.txt")).Select(line => line.Trim()).Where(line => line.Length > 0))
            {
                string[] parts = database.Split('/');
                Require(parts.Length == 2 && tests.Contains($"{parts[1]}.{parts[0]}"), $"{name}: {database} has no test project in Tests/.");
            }
        }

        CheckWords(name, folder);
        string[] questions = Questions(name);
        Require(questions.Length > 0, $"{name}: questions/ has no .rq file.");
        foreach (string question in questions)
        {
            Require(File.Exists(Path.ChangeExtension(question, ".csv")), $"{name}: {Path.GetFileNameWithoutExtension(question)} has no expected answer (.csv).");
        }
    }

    Console.WriteLine("rules  checked");
}

// An agent reads the README, not every .ttl file, so a word that is named in neither place is not found.
void CheckWords(string name, string folder)
{
    string[] pages = [Path.Combine(folder, "README.md"), Path.Combine(folder, "words.md")];
    string named = string.Join('\n', pages.Where(File.Exists).Select(File.ReadAllText));
    string ontology = Path.Combine(folder, "ontology");
    foreach (string file in Directory.Exists(ontology) ? Directory.GetFiles(ontology, "*.ttl") : [])
    {
        foreach (Match word in Regex.Matches(File.ReadAllText(file), @"^([a-z]+:\w+)\s+a\s+(?:owl|rdfs):", RegexOptions.Multiline))
        {
            string term = word.Groups[1].Value;
            Require(Regex.IsMatch(named, $@"`[^`\n]*{Regex.Escape(term)}(?!\w)"), $"{name}: {term} is named in neither README.md nor words.md.");
        }
    }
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

Outcome Run(string program, string[] arguments)
{
    ProcessStartInfo start = new(program, arguments)
    {
        WorkingDirectory = root,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        StandardOutputEncoding = Encoding.UTF8,
        StandardErrorEncoding = Encoding.UTF8,
    };
    using Process process = Process.Start(start)!;
    Task<string> error = process.StandardError.ReadToEndAsync();
    string output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    return new Outcome(process.ExitCode, output, error.Result);
}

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
