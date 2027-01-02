// Turns the Cobertura files that "dotnet test" writes into the published coverage report:
// a page (index.html) and the README's badge (badge.svg).
//
//   dotnet run --file make-coverage-report.cs -- <results directory> <output directory> <commit sha>
//
// Run it from the repository root. It measures the production projects ScOWL-Nest.slnx lists. A
// line or branch counts as covered when any test project covers it. A project that no test
// loads is listed as not measured and is not in the totals. Base class library only.

using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

const string Repository = "https://github.com/StewartScottRogers/ScOWL-Nest";

if (args.Length != 3)
{
    Console.Error.WriteLine("usage: make-coverage-report.cs <results directory> <output directory> <commit sha>");
    return 2;
}

(string resultsDirectory, string outputDirectory, string commit) = (args[0], args[1], args[2]);

string[] productionProjects = XDocument.Load("ScOWL-Nest.slnx")
    .Descendants("Project")
    .Select(project => project.Attribute("Path")!.Value.Replace('\\', '/'))
    .Where(path => !path.EndsWith("Tests.csproj", StringComparison.Ordinal))
    .Order(StringComparer.Ordinal)
    .ToArray();

string[] reports = Directory.GetFiles(resultsDirectory, "*.cobertura.xml", SearchOption.AllDirectories);
if (reports.Length == 0)
{
    Console.Error.WriteLine($"make-coverage-report: no *.cobertura.xml under {resultsDirectory}");
    return 1;
}

Dictionary<string, Dictionary<(string File, int Line), LineCoverage>> linesByProject = productionProjects
    .ToDictionary(project => project, _ => new Dictionary<(string, int), LineCoverage>());
string repositoryRoot = Directory.GetCurrentDirectory().Replace('\\', '/') + "/";
foreach (string report in reports)
{
    foreach (XElement sourceClass in XDocument.Load(report).Descendants("class"))
    {
        string file = sourceClass.Attribute("filename")!.Value.Replace('\\', '/').Replace(repositoryRoot, "");
        string? project = productionProjects.FirstOrDefault(path => file.StartsWith(FolderOf(path), StringComparison.Ordinal));
        if (project is null || file.Contains("/obj/", StringComparison.Ordinal))
        {
            continue;
        }

        foreach (XElement line in sourceClass.Elements("lines").Elements("line"))
        {
            (string, int) place = (file, int.Parse(line.Attribute("number")!.Value, CultureInfo.InvariantCulture));
            LineCoverage current = LineCoverage.Read(line);
            Dictionary<(string, int), LineCoverage> lines = linesByProject[project];
            lines[place] = lines.TryGetValue(place, out LineCoverage? earlier) ? earlier.BestOf(current) : current;
        }
    }
}

ProjectCoverage[] measured = linesByProject
    .Where(entry => entry.Value.Count > 0)
    .Select(entry => ProjectCoverage.Of(NameOf(entry.Key), entry.Value.Values))
    .ToArray();
string[] notMeasured = linesByProject
    .Where(entry => entry.Value.Count == 0)
    .Select(entry => NameOf(entry.Key))
    .ToArray();
if (measured.Length == 0)
{
    Console.Error.WriteLine("make-coverage-report: the reports hold no production code");
    return 1;
}

ProjectCoverage total = ProjectCoverage.Of("Total", linesByProject.Values.SelectMany(lines => lines.Values));
string[] uncovered = linesByProject.Values
    .SelectMany(lines => lines)
    .Where(entry => !entry.Value.IsFullyCovered)
    .OrderBy(entry => entry.Key.File, StringComparer.Ordinal)
    .ThenBy(entry => entry.Key.Line)
    .Select(entry => $"{entry.Key.File}#L{entry.Key.Line}")
    .ToArray();

Directory.CreateDirectory(outputDirectory);
var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
File.WriteAllText(Path.Combine(outputDirectory, "badge.svg"), Badge(total), utf8);
File.WriteAllText(Path.Combine(outputDirectory, "index.html"), Page(total, measured, notMeasured, uncovered, commit), utf8);
Console.WriteLine($"coverage: {total.LineText} lines, {total.BranchText} branches; not measured: {string.Join(", ", notMeasured.DefaultIfEmpty("none"))}");
return 0;

static string FolderOf(string projectPath) => projectPath[..(projectPath.LastIndexOf('/') + 1)];

static string NameOf(string projectPath) => Path.GetFileNameWithoutExtension(projectPath);

static string Html(string text) => WebUtility.HtmlEncode(text);

static string Badge(ProjectCoverage total)
{
    const int LabelWidth = 62;
    string value = $"{total.LineText} lines · {total.BranchText} branches";
    int valueWidth = 10 + (int)Math.Ceiling(value.Length * 6.3);
    int width = LabelWidth + valueWidth;
    double lowest = Math.Min(total.LinePercent, total.BranchPercent);
    string colour = lowest switch
    {
        100 => "#2e7d32",
        >= 80 => "#b58900",
        _ => "#c62828",
    };
    return $"""
        <svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="20" role="img" aria-label="coverage: {value}">
          <title>coverage: {value}</title>
          <rect width="{width}" height="20" rx="3" fill="#555"/>
          <rect x="{LabelWidth}" width="{valueWidth}" height="20" rx="3" fill="{colour}"/>
          <rect x="{LabelWidth}" width="4" height="20" fill="{colour}"/>
          <g fill="#fff" font-family="Verdana,DejaVu Sans,sans-serif" font-size="11" text-anchor="middle">
            <text x="{LabelWidth / 2}" y="14">coverage</text>
            <text x="{LabelWidth + (valueWidth / 2)}" y="14">{value}</text>
          </g>
        </svg>
        """;
}

static string Page(ProjectCoverage total, ProjectCoverage[] measured, string[] notMeasured, string[] uncovered, string commit)
{
    string rows = string.Concat(measured
        .Append(total)
        .Select(project => $"<tr><td>{Html(project.Name)}</td><td>{project.LineText} ({project.LinesCovered} of {project.Lines})</td><td>{(project.Branches == 0 ? "no branches" : $"{project.BranchText} ({project.BranchesCovered} of {project.Branches})")}</td></tr>\n"));
    string notMeasuredText = notMeasured.Length == 0
        ? "None. Every production project is measured."
        : $"{Html(string.Join(", ", notMeasured))}. No line of these was measured, so they are not in the total: either no test loads them, or they hold no code that runs.";
    string uncoveredText = uncovered.Length == 0
        ? "<p>None.</p>"
        : $"<ul>{string.Concat(uncovered.Select(place => $"<li><a href=\"{Repository}/blob/{Html(commit)}/{Html(place)}\"><code>{Html(place)}</code></a></li>\n"))}</ul>";
    string measuredAt = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    string shortCommit = commit[..Math.Min(7, commit.Length)];
    return $$"""
        <!doctype html>
        <html lang="en">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>ScOWL-Nest coverage</title>
        <style>
          :root { color-scheme: light dark; }
          body { max-width: 900px; margin: 0 auto; padding: 24px 16px 48px; font: 16px/1.5 system-ui, sans-serif; }
          .table { overflow-x: auto; }
          table { width: 100%; border-collapse: collapse; }
          th, td { text-align: left; padding: 8px; border-bottom: 1px solid #8886; }
          tr:last-child td { font-weight: 600; }
        </style>
        </head>
        <body>
        <p><a href="../">Video</a> · <a href="{{Repository}}">GitHub</a></p>
        <h1>ScOWL-Nest coverage</h1>
        <p>Measured {{measuredAt}} UTC on {{Html(RuntimeInformation.OSDescription)}}, from commit <a href="{{Repository}}/commit/{{Html(commit)}}"><code>{{Html(shortCommit)}}</code></a>.</p>
        <div class="table"><table>
        <tr><th>Project</th><th>Lines covered</th><th>Branches covered</th></tr>
        {{rows}}</table></div>
        <h2>Not measured</h2>
        <p>{{notMeasuredText}}</p>
        <h2>Lines not fully covered</h2>
        {{uncoveredText}}
        </body>
        </html>
        """;
}

/// <summary>One source line: whether it ran, and how many of its branches were taken.</summary>
internal sealed record LineCoverage(bool WasRun, int BranchesCovered, int Branches)
{
    internal bool IsFullyCovered => WasRun && BranchesCovered == Branches;

    internal static LineCoverage Read(XElement line)
    {
        bool wasRun = line.Attribute("hits")!.Value != "0";
        // For example condition-coverage="50% (1/2)"; a line with no branch has no such attribute.
        Match branches = Regex.Match(line.Attribute("condition-coverage")?.Value ?? "", @"\((\d+)/(\d+)\)");
        return branches.Success
            ? new LineCoverage(wasRun, int.Parse(branches.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(branches.Groups[2].Value, CultureInfo.InvariantCulture))
            : new LineCoverage(wasRun, 0, 0);
    }

    internal LineCoverage BestOf(LineCoverage other) =>
        new(WasRun || other.WasRun, Math.Max(BranchesCovered, other.BranchesCovered), Math.Max(Branches, other.Branches));
}

/// <summary>The line and branch counts of one project, or of all of them.</summary>
internal sealed record ProjectCoverage(string Name, int LinesCovered, int Lines, int BranchesCovered, int Branches)
{
    internal double LinePercent => PercentOf(LinesCovered, Lines);

    internal double BranchPercent => PercentOf(BranchesCovered, Branches);

    internal string LineText => TextOf(LinePercent);

    internal string BranchText => TextOf(BranchPercent);

    internal static ProjectCoverage Of(string name, IEnumerable<LineCoverage> lines)
    {
        LineCoverage[] all = lines.ToArray();
        return new ProjectCoverage(name, all.Count(line => line.WasRun), all.Length, all.Sum(line => line.BranchesCovered), all.Sum(line => line.Branches));
    }

    private static double PercentOf(int covered, int all) => all == 0 ? 100 : 100.0 * covered / all;

    // Rounded down, so that 99.96% never reads as 100%.
    private static string TextOf(double percent) => (Math.Floor(percent * 10) / 10).ToString("0.#", CultureInfo.InvariantCulture) + "%";
}
