using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ScOWL.Cli;
using ScOWL.Command.Abstractions;

namespace ScOWL.Mcp;

/// <summary>
/// Lets AI agents ask questions over the Model Context Protocol: one JSON message on each line. It speaks the
/// version of July 2026, and the older ones that start with a handshake.
/// </summary>
public sealed class McpServer
{
    private const string MostAnswers = "200";
    private const string CurrentVersion = "2026-07-28";
    private const string MetaPrefix = "io.modelcontextprotocol/";
    private const int MostFaults = 3;
    private const int DefaultSeconds = 120;
    private const int LongestSeconds = 1_000_000;
    private const string HostIsFine = "The host works as normal.";

    // A database is given 5 seconds to stop, and connecting to one can take as long again.
    private static readonly TimeSpan UsualTimeToStop = TimeSpan.FromSeconds(10);

    // Far longer than any question. Without a limit, one endless line takes all memory and ends the server.
    private const int LongestMessage = 4 * 1024 * 1024;

    // A script ends the input right after its questions, so the tools get a moment. A client that shuts the server
    // down kills it after about 2 seconds, and a killed server cannot stop anything in the database.
    private static readonly TimeSpan TimeToFinish = TimeSpan.FromSeconds(1);

    private const int ParseError = -32700;
    private const int InvalidRequest = -32600;
    private const int UnknownMethod = -32601;
    private const int InvalidParameters = -32602;
    private const int InternalError = -32603;
    private const int UnsupportedVersion = -32022;

    private static readonly string[] HandshakeVersions = ["2025-11-25", "2025-06-18", "2025-03-26", "2024-11-05"];
    private static readonly string[] KnownOptions = ["--ontology", "--database", "--connection", "--timeout"];

    private readonly IReadOnlyList<IScOWLCommand> _commands;
    private readonly McpTool[] _tools;
    private readonly CancellableCalls _calls = new();
    private readonly Lock _writing = new();
    private readonly TextWriter _output;
    private readonly TextWriter _error;
    private readonly string _offSwitch;
    private readonly TimeSpan _timeToStop;
    private readonly TimeSpan _timeLimit;

    // Only the thread that runs the tools counts these.
    private int _faults;

    private McpServer(IReadOnlyList<IScOWLCommand> commands, IReadOnlyList<string> options, TextWriter output, TextWriter error, string offSwitch, TimeSpan timeToStop)
    {
        _commands = commands;
        _output = output;
        _error = error;
        _offSwitch = offSwitch;
        _timeToStop = timeToStop;
        string[] ontologyOptions = options
            .Chunk(2)
            .Where(option => option[0] == "--ontology")
            .SelectMany(option => option)
            .ToArray();
        string[] databaseOptions = options
            .Chunk(2)
            .Where(option => option[0] is "--database" or "--connection")
            .SelectMany(option => option)
            .ToArray();
        // Only 'ask' runs a question, so only it takes the time limit.
        string[] limitOptions = options
            .Chunk(2)
            .Where(option => option[0] == "--timeout")
            .SelectMany(option => option)
            .ToArray();
        // The server keeps the time, for every tool. A limit that is no number of seconds is left to 'ask', which says so.
        bool isLimit = int.TryParse(limitOptions.LastOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out int given) && given is > 0 and <= LongestSeconds;
        _timeLimit = TimeSpan.FromSeconds(isLimit ? given : DefaultSeconds);
        limitOptions = isLimit ? [] : limitOptions;
        options = [.. ontologyOptions, .. databaseOptions];
        _tools =
        [
            new McpTool(
                "describe",
                "Lists the classes of the database's ontology or, given a name, says what one class, table or property means and where it is in the database, with the IRIs that 'ask' needs. Call it before 'ask'.",
                "name",
                "A class, a table or a property, such as Customer, Sales.Customer or buyer. Leave it out to list every class.",
                IsRequired: false,
                name => ["describe", .. ontologyOptions, .. name is null ? Array.Empty<string>() : [name]]),
            new McpTool(
                "ask",
                $"Answers a SPARQL question from the database, read-only, as CSV with at most {MostAnswers} answers. Supported: PREFIX, SELECT [DISTINCT], triple patterns, OPTIONAL, UNION, MINUS, BIND, VALUES, FILTER with comparisons, IN, &&, || and !, + - * / such as SUM(?price * ?quantity), CONTAINS, STRSTARTS, STRENDS, LCASE, UCASE, STR, LANG, CONCAT, STRLEN, SUBSTR, ABS, ROUND, YEAR, MONTH, DAY, IF, COALESCE, BOUND, REGEX for plain texts, FILTER EXISTS and NOT EXISTS, paths of properties with /, ^ and | (not +, *, ? or !), COUNT, SUM, AVG, MIN, MAX, GROUP BY, HAVING, ORDER BY, LIMIT and OFFSET.",
                "query",
                "The SPARQL question.",
                IsRequired: true,
                query => ["ask", .. options, .. limitOptions, "--most-answers", MostAnswers, "--query", query!]),
            new McpTool(
                "explain",
                "Shows the SQL that a SPARQL question becomes, without running it, and warns about variables that look misspelled. Use it when an answer from 'ask' is surprising or empty.",
                "query",
                "The SPARQL question, as for 'ask'.",
                IsRequired: true,
                query => ["explain", .. options, "--query", query!]),
            new McpTool(
                "draft",
                "Writes a first ontology for every table of the database, with links to its columns, as Turtle. It changes nothing. Use it to extend the ontology files. A person has to check the result, because a database does not say what its columns mean.",
                "base",
                "The IRI that the new names begin with, such as http://example.com/. Leave it out to use that one.",
                IsRequired: false,
                start => ["draft", .. databaseOptions, .. start is null ? Array.Empty<string>() : ["--base", start]]),
            new McpTool(
                "coverage",
                "Lists the tables and columns of the database that the ontology does not link, so that 'ask' cannot reach them. Use it to see why something cannot be asked, or what to add to the ontology.",
                "table",
                "A table or view, such as Customer or Sales.Customer. Leave it out for the whole database.",
                IsRequired: false,
                table => ["coverage", .. options, .. table is null ? Array.Empty<string>() : [table]]),
        ];
    }

    /// <summary>Serves until the input ends. Tools that have not finished 1 second later are stopped, without an answer.</summary>
    /// <param name="commands">The ScOWL commands.</param>
    /// <param name="arguments">The ontology and database to serve, as <c>scowl ask</c> takes them.</param>
    /// <param name="input">The messages from the agent.</param>
    /// <param name="output">Where the answers go. Nothing else may be written there.</param>
    /// <param name="error">Where messages for people go.</param>
    /// <returns>The exit code.</returns>
    public static int Run(IReadOnlyList<IScOWLCommand> commands, IReadOnlyList<string> arguments, TextReader input, TextWriter output, TextWriter error) =>
        Run(commands, arguments, input, output, error, TimeToFinish);

    // A test that is about something else gives the tools all the time that they need, however busy the computer is.
    internal static int Run(
        IReadOnlyList<IScOWLCommand> commands,
        IReadOnlyList<string> arguments,
        TextReader input,
        TextWriter output,
        TextWriter error,
        TimeSpan timeToFinish,
        string? offSwitch = null,
        TimeSpan? timeToStop = null)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        bool isUnderstood = arguments.Count % 2 == 0 && arguments.Chunk(2).All(option => KnownOptions.Contains(option[0]));
        if (!isUnderstood || !arguments.Contains("--ontology") || !arguments.Contains("--database"))
        {
            error.WriteLine("Usage: scowl-mcp --ontology <file or folder>... --database <kind> [--connection <information>] [--timeout <seconds>]");
            return ScOWLExitCodes.UsageError;
        }

        new McpServer(commands, arguments, output, error, offSwitch ?? FindOffSwitch(), timeToStop ?? UsualTimeToStop).Serve(input, timeToFinish);
        return ScOWLExitCodes.Success;
    }

    // One file turns off all the tools of ohreallymedia that plug into another program.
    private static string FindOffSwitch()
    {
        string? local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        string folder = string.IsNullOrEmpty(local)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share")
            : local;
        return Path.Combine(folder, "darkfactory", "tools-off");
    }

    // A tool can take long, so tools have a thread of their own. This one goes on reading, to answer a ping or to stop a tool.
    private void Serve(TextReader input, TimeSpan timeToFinish)
    {
        using BlockingCollection<JsonNode> toolCalls = [];
        Thread tools = new(() =>
        {
            foreach (JsonNode content in toolCalls.GetConsumingEnumerable())
            {
                Write(AnswerLine(content));
            }
        });
        tools.Start();
        StringBuilder line = new();
        while (TryReadLine(input, line, out bool isTooLong))
        {
            if (isTooLong)
            {
                Write(CreateError(null, new McpException(InvalidRequest, $"A message can have at most {LongestMessage} characters.")));
                continue;
            }

            string message = line.ToString();
            if (!string.IsNullOrWhiteSpace(message))
            {
                Take(message, toolCalls);
            }
        }

        toolCalls.CompleteAdding();
        if (!tools.Join(timeToFinish) && _calls.CancelAll())
        {
            _error.WriteLine("scowl-mcp: the input has ended, so the tools that have not finished are stopped.");
        }

        tools.Join();
    }

    // TextReader.ReadLine keeps a whole line, however long. This keeps only as much as a message may have.
    private static bool TryReadLine(TextReader input, StringBuilder line, out bool isTooLong)
    {
        line.Clear();
        isTooLong = false;
        int next = input.Read();
        if (next < 0)
        {
            return false;
        }

        while (next >= 0 && next != '\n')
        {
            if (line.Length < LongestMessage)
            {
                line.Append((char)next);
            }
            else
            {
                isTooLong = true;
            }

            next = input.Read();
        }

        return true;
    }

    // JsonNode reads a name or a text only when it is first used, and fails then. This reads them all at once,
    // so that nothing later on, on whichever thread, meets one that cannot be read.
    private static bool CanBeRead(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                HashSet<string> names = new(StringComparer.Ordinal);
                return element.EnumerateObject().All(member => names.Add(member.Name) && CanBeRead(member.Value));
            case JsonValueKind.Array:
                return element.EnumerateArray().All(CanBeRead);
            case JsonValueKind.String:
                _ = element.GetString();
                return true;
            default:
                return true;
        }
    }

    private static JsonNode? Parse(string line)
    {
        // A document refuses nesting deeper than 64, which also bounds how deep CanBeRead goes.
        using JsonDocument document = JsonDocument.Parse(line);
        bool canBeRead;
        try
        {
            canBeRead = CanBeRead(document.RootElement);
        }
        catch (InvalidOperationException)
        {
            // Half of a pair of UTF-16 surrogates, such as \ud800, is no text.
            canBeRead = false;
        }

        return canBeRead
            ? JsonNode.Parse(line)
            : throw new McpException(InvalidRequest, "This message names a member twice, or has half of a Unicode character.");
    }

    private void Take(string line, BlockingCollection<JsonNode> toolCalls)
    {
        JsonNode? content;
        try
        {
            content = Parse(line);
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            Write(CreateError(null, new McpException(ParseError, "This is not JSON.")));
            return;
        }
        catch (McpException exception)
        {
            Write(CreateError(null, exception));
            return;
        }

        if (_calls.Take(content))
        {
            toolCalls.Add(content!);
        }
        else
        {
            Write(AnswerLine(content));
        }
    }

    private void Write(JsonNode? answer)
    {
        if (answer is not null)
        {
            lock (_writing)
            {
                _output.WriteLine(answer.ToJsonString());
            }
        }
    }

    private JsonNode? AnswerLine(JsonNode? content)
    {
        // In the version of March 2025, one line can hold several messages, and their answers share a line too.
        if (content is not JsonArray { Count: > 0 } messages)
        {
            return Answer(content);
        }

        JsonArray answers = [.. messages.Select(Answer).Where(answer => answer is not null)];
        return answers.Count > 0 ? answers : null;
    }

    // One bad message must not end the server, so everything that goes wrong becomes an answer.
    private JsonObject? Answer(JsonNode? content)
    {
        JsonNode? id = null;
        CancellationToken cancellation = CancellationToken.None;
        try
        {
            if (content is not JsonObject message || message["method"] is not JsonValue methodNode || !methodNode.TryGetValue(out string? method))
            {
                throw new McpException(InvalidRequest, "This is not a request.");
            }

            // A message without an id is a notification, which gets no answer.
            if (!message.TryGetPropertyValue("id", out id))
            {
                return null;
            }

            JsonObject parameters = message["params"] as JsonObject ?? [];
            cancellation = method == CancellableCalls.Method ? _calls.Find(id) : cancellation;
            if (cancellation.IsCancellationRequested)
            {
                return null;
            }

            JsonObject result = CreateResult(method, parameters, cancellation);
            return cancellation.IsCancellationRequested ? null : CreateAnswer(id, "result", result);
        }
        catch (Exception) when (cancellation.IsCancellationRequested)
        {
            // Whoever cancels a call expects no answer to it.
            return null;
        }
        catch (McpException exception)
        {
            return CreateError(id, exception);
        }
        catch (Exception exception)
        {
            _error.WriteLine(exception);
            return CreateError(id, new McpException(InternalError, "ScOWL failed. Its error output says why."));
        }
        finally
        {
            _calls.Forget(id, cancellation);
        }
    }

    private JsonObject CreateResult(string method, JsonObject parameters, CancellationToken cancellation)
    {
        ThrowIfVersionIsUnsupported(parameters);
        return method switch
        {
            "initialize" => CreateHandshake(parameters),
            "server/discover" => Cacheable(new JsonObject
            {
                ["supportedVersions"] = SupportedVersions(),
                ["capabilities"] = Capabilities(),
            }),
            "ping" => [],
            "tools/list" => Cacheable(new JsonObject { ["tools"] = new JsonArray([.. _tools.Select(tool => tool.ToJson())]) }),
            CancellableCalls.Method => Complete(CallTool(parameters, cancellation)),
            _ => throw new McpException(UnknownMethod, $"There is no method '{method}'."),
        };
    }

    private JsonObject CallTool(JsonObject parameters, CancellationToken cancellation)
    {
        string? name = TextOf(parameters, "name");
        McpTool tool = _tools.FirstOrDefault(candidate => candidate.Name == name)
            ?? throw new McpException(InvalidParameters, $"There is no tool '{name}'.");
        // The protocol says that the arguments are an object, so anything else is a broken request.
        JsonObject arguments = parameters["arguments"] switch
        {
            null => [],
            JsonObject given => given,
            _ => throw new McpException(InvalidParameters, "'arguments' must be an object."),
        };
        if (tool.FindProblem(arguments) is string problem)
        {
            return CreateToolResult(problem, isError: true);
        }

        return FindWhyOffLine() is string reason
            ? CreateToolResult(reason, isError: true)
            : RunTool(tool, TextOf(arguments, tool.Parameter), cancellation);
    }

    private string? FindWhyOffLine()
    {
        if (File.Exists(_offSwitch))
        {
            return $"ScOWL is off line: the file {_offSwitch} turns it off. {HostIsFine} Delete the file to turn ScOWL on again.";
        }

        return _faults < MostFaults
            ? null
            : $"ScOWL is off line: its tools have failed {MostFaults} times since it started. {HostIsFine} Restart this server to try again, "
                + $"update it with 'dotnet tool update --global ScOWLy.ScOWL.Mcp --prerelease', or create the file {_offSwitch} to turn it off.";
    }

    // A command runs on a thread of its own, so that one that does not stop can be left behind, and the next call answered.
    private JsonObject RunTool(McpTool tool, string? text, CancellationToken cancellation)
    {
        // Nothing here is disposed, because a command that was left behind goes on using it.
        StringWriter output = new();
        StringWriter error = new();
        CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        ScOWLInvocation invocation = new(tool.CreateCommandLine(text), TextReader.Null, output, error, stop.Token);
        Task<int> call = Task.Factory.StartNew(() => ScOWLCli.Run(_commands, invocation), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        // This thread, which is the server's own, measures the time. A timer would wait for a free thread of .NET's
        // pool, and on a busy computer the command can end before the timer runs.
        bool isLate = false;
        try
        {
            isLate = Task.WaitAny([call], (int)_timeLimit.TotalMilliseconds, cancellation) < 0;
        }
        catch (OperationCanceledException)
        {
            // The client gave the call up.
        }

        if (isLate)
        {
            // The command is told on another thread, so that one that answers slowly does not hold up this one.
            _ = stop.CancelAsync();
        }

        if ((isLate || cancellation.IsCancellationRequested) && Task.WaitAny([call], _timeToStop) < 0)
        {
            _faults++;
            _error.WriteLine($"scowl-mcp: '{tool.Name}' did not stop when asked to, and was left behind.");
            cancellation.ThrowIfCancellationRequested();
            return CreateToolResult($"'{tool.Name}' did not stop when its time was up, so ScOWL no longer waits for it. {HostIsFine}", isError: true);
        }

        double seconds = _timeLimit.TotalSeconds;
        string what = tool.Name == "ask" ? "the question" : $"'{tool.Name}'";
        string late = $"{what} took longer than {seconds} {(seconds == 1 ? "second" : "seconds")} and was stopped. Start scowl-mcp with --timeout to allow more.";
        int exitCode;
        try
        {
            exitCode = call.GetAwaiter().GetResult();
        }
        catch (Exception) when (isLate)
        {
            return CreateToolResult(late, isError: true);
        }
        catch (Exception) when (!cancellation.IsCancellationRequested)
        {
            _faults++;
            throw;
        }

        if (exitCode != ScOWLExitCodes.Success && isLate)
        {
            return CreateToolResult(late, isError: true);
        }

        if (exitCode != ScOWLExitCodes.Success)
        {
            return CreateToolResult(output.ToString() + error, isError: true);
        }

        // Warnings get a block of their own, so that an answer such as draft's Turtle can be saved as it is.
        string warnings = error.ToString();
        return CreateToolResult(output.ToString(), isError: false, warnings.Length > 0 ? warnings : null);
    }

    private static JsonObject CreateToolResult(string text, bool isError, string? warnings = null)
    {
        JsonArray content = new(TextBlock(text));
        if (warnings is not null)
        {
            content.Add((JsonNode)TextBlock(warnings));
        }

        return new JsonObject { ["content"] = content, ["isError"] = isError };
    }

    private static JsonObject TextBlock(string text) => new() { ["type"] = "text", ["text"] = text };

    private static JsonObject CreateHandshake(JsonObject parameters)
    {
        string? requested = TextOf(parameters, "protocolVersion");
        return new JsonObject
        {
            ["protocolVersion"] = HandshakeVersions.Contains(requested) ? requested : HandshakeVersions[0],
            ["capabilities"] = Capabilities(),
            ["serverInfo"] = ServerInformation(),
        };
    }

    private static void ThrowIfVersionIsUnsupported(JsonObject parameters)
    {
        string? requested = parameters["_meta"] is JsonObject meta ? TextOf(meta, MetaPrefix + "protocolVersion") : null;
        if (requested is not null && requested != CurrentVersion && !HandshakeVersions.Contains(requested))
        {
            throw new McpException(
                UnsupportedVersion,
                "Unsupported protocol version",
                new JsonObject { ["supported"] = SupportedVersions(), ["requested"] = requested });
        }
    }

    private static string? TextOf(JsonObject json, string name) =>
        json[name] is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    private static JsonArray SupportedVersions() => [CurrentVersion, .. HandshakeVersions];

    private static JsonObject Capabilities() => new() { ["tools"] = new JsonObject() };

    private static JsonObject ServerInformation() => new() { ["name"] = "scowl", ["version"] = ScOWLCli.Version };

    private static JsonObject Cacheable(JsonObject result)
    {
        const int OneHour = 3_600_000;
        result["ttlMs"] = OneHour;
        result["cacheScope"] = "private";
        return Complete(result);
    }

    // Older clients ignore these members.
    private static JsonObject Complete(JsonObject result)
    {
        result["resultType"] = "complete";
        result["_meta"] = new JsonObject { [MetaPrefix + "serverInfo"] = ServerInformation() };
        return result;
    }

    private static JsonObject CreateAnswer(JsonNode? id, string kind, JsonObject content) => new()
    {
        ["jsonrpc"] = "2.0",
        ["id"] = id?.DeepClone(),
        [kind] = content,
    };

    private static JsonObject CreateError(JsonNode? id, McpException exception)
    {
        JsonObject error = new() { ["code"] = exception.Code, ["message"] = exception.Message };
        if (exception.Details is not null)
        {
            error["data"] = exception.Details;
        }

        return CreateAnswer(id, "error", error);
    }
}
