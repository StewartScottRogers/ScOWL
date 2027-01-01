using System.IO.Pipes;
using System.Text.Json.Nodes;
using ScOWL.Cli;
using ScOWL.Command.Abstractions;

namespace ScOWL.Mcp;

[TestClass]
public sealed class McpServerTests
{
    private readonly StringWriter _error = new();

    [TestMethod]
    [DataRow("2024-11-05")]
    [DataRow("2025-03-26")]
    [DataRow("2025-06-18")]
    [DataRow("2025-11-25")]
    public void Initialize_OlderClient_GetsItsOwnVersion(string version)
    {
        JsonNode result = Send($$$"""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"{{{version}}}"}}""")["result"]!;

        Assert.AreEqual(version, (string?)result["protocolVersion"]);
        Assert.IsNotNull(result["capabilities"]!["tools"]);
    }

    [TestMethod]
    public void Initialize_UnknownVersion_GetsTheNewestHandshakeVersion()
    {
        JsonNode answer = Send("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"1999-01-01"}}""");

        Assert.AreEqual("2025-11-25", (string?)answer["result"]!["protocolVersion"]);
    }

    [TestMethod]
    public void ServerJson_BothVersions_AreScOWLsOwn()
    {
        JsonNode description = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "server.json")))!;

        Assert.AreEqual(ScOWLCli.Version, (string?)description["version"]);
        Assert.AreEqual(ScOWLCli.Version, (string?)description["packages"]![0]!["version"]);
    }

    [TestMethod]
    public void Discover_NewerClient_GetsTheVersions()
    {
        JsonNode result = Send("""{"jsonrpc":"2.0","id":"d","method":"server/discover","params":{"_meta":{"io.modelcontextprotocol/protocolVersion":"2026-07-28"}}}""")["result"]!;

        Assert.AreEqual("2026-07-28", (string?)result["supportedVersions"]![0]);
        Assert.AreEqual("complete", (string?)result["resultType"]);
    }

    [TestMethod]
    public void ToolsList_EveryTool_IsReadOnly()
    {
        JsonArray tools = Send("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}""")["result"]!["tools"]!.AsArray();

        CollectionAssert.AreEqual(new[] { "describe", "ask", "explain", "draft", "coverage" }, tools.Select(tool => (string?)tool!["name"]).ToArray());
        Assert.IsTrue(tools.All(tool => (bool)tool!["annotations"]!["readOnlyHint"]!));
    }

    [TestMethod]
    public void ToolsCall_Ask_RunsTheCommandWithTheServersOptions()
    {
        JsonNode result = Call("ask", """{"query":"--sneaky"}""");

        Assert.IsFalse((bool)result["isError"]!);
        Assert.AreEqual("--ontology|a.ttl|--database|db|--connection|here|--most-answers|200|--query|--sneaky", TextOf(result));
    }

    [TestMethod]
    public void ToolsCall_Explain_RunsTheCommandWithTheServersOptions() =>
        Assert.AreEqual("--ontology|a.ttl|--database|db|--connection|here|--query|SELECT", TextOf(Call("explain", """{"query":"SELECT"}""")));

    [TestMethod]
    public void ToolsCall_Draft_GetsOnlyTheDatabase()
    {
        Assert.AreEqual("--database|db|--connection|here", TextOf(Call("draft", "{}")));
        Assert.AreEqual("--database|db|--connection|here|--base|x:/", TextOf(Call("draft", """{"base":"x:/"}""")));
    }

    [TestMethod]
    public void ToolsCall_Coverage_RunsTheCommandWithTheServersOptions()
    {
        Assert.AreEqual("--ontology|a.ttl|--database|db|--connection|here", TextOf(Call("coverage", "{}")));
        Assert.AreEqual("--ontology|a.ttl|--database|db|--connection|here|Store", TextOf(Call("coverage", """{"table":"Store"}""")));
    }

    [TestMethod]
    public void ToolsCall_Describe_GetsOnlyTheOntology()
    {
        Assert.AreEqual("--ontology|a.ttl|Store", TextOf(Call("describe", """{"name":"Store"}""")));
        Assert.AreEqual("--ontology|a.ttl", TextOf(Call("describe", "{}")));
    }

    [TestMethod]
    public void ToolsCall_FailingCommand_TellsTheAgentWhy()
    {
        JsonNode result = Call("ask", """{"query":"fail"}""");

        Assert.IsTrue((bool)result["isError"]!);
        Assert.Contains("it failed", TextOf(result));
    }

    [TestMethod]
    public void ToolsCall_SucceedingWithWarnings_KeepsThemApartFromTheAnswer()
    {
        JsonArray content = (JsonArray)Call("draft", """{"base":"warn"}""")["content"]!;

        Assert.HasCount(2, content);
        Assert.AreEqual("--database|db|--connection|here|--base|warn", (string?)content[0]!["text"]);
        Assert.AreEqual("warning: something is left out", (string?)content[1]!["text"]);
    }

    [TestMethod]
    public void ToolsCall_SucceedingWithoutWarnings_HasOneBlock() =>
        Assert.HasCount(1, (JsonArray)Call("draft", "{}")["content"]!);

    [TestMethod]
    public void ToolsCall_MissingQuery_IsAnErrorResult()
    {
        JsonNode result = Call("ask", "{}");

        Assert.IsTrue((bool)result["isError"]!);
        Assert.AreEqual("'query' is missing.", TextOf(result));
    }

    [TestMethod]
    [DataRow("ask", """{"query":5}""", "'query' must be a string, not a number.")]
    [DataRow("explain", """{"query":true}""", "'query' must be a string, not a boolean.")]
    [DataRow("describe", """{"name":["Store"]}""", "'name' must be a string, not an array.")]
    [DataRow("draft", """{"base":{}}""", "'base' must be a string, not an object.")]
    [DataRow("coverage", """{"table":null}""", "'table' must be a string, not null.")]
    public void ToolsCall_ArgumentOfTheWrongType_SaysWhichTypeIsExpected(string tool, string arguments, string message)
    {
        JsonNode result = Call(tool, arguments);

        Assert.IsTrue((bool)result["isError"]!);
        Assert.AreEqual(message, TextOf(result));
    }

    [TestMethod]
    [DataRow("describe", """{"class":"Store"}""", "There is no argument 'class'. 'describe' takes only 'name'.")]
    [DataRow("ask", """{"Query":"SELECT"}""", "There is no argument 'Query'. 'ask' takes only 'query'.")]
    [DataRow("ask", """{"query":"SELECT","limit":5,"format":"json"}""", "There is no argument 'limit' or 'format'. 'ask' takes only 'query'.")]
    public void ToolsCall_UnknownArgument_IsRefusedByName(string tool, string arguments, string message)
    {
        JsonNode result = Call(tool, arguments);

        Assert.IsTrue((bool)result["isError"]!);
        Assert.AreEqual(message, TextOf(result));
    }

    [TestMethod]
    [DataRow("5")]
    [DataRow("\"Store\"")]
    [DataRow("[]")]
    public void ToolsCall_ArgumentsThatAreNoObject_AreAProtocolError(string arguments)
    {
        JsonNode answer = Send("""{"id":1,"method":"tools/call","params":{"name":"describe","arguments":ARGUMENTS}}""".Replace("ARGUMENTS", arguments));

        Assert.AreEqual(-32602, (int)answer["error"]!["code"]!);
    }

    [TestMethod]
    [DataRow("""{"name":"describe"}""")]
    [DataRow("""{"name":"describe","arguments":null}""")]
    public void ToolsCall_WithoutArguments_RunsTheCommand(string parameters) =>
        Assert.AreEqual(
            "--ontology|a.ttl",
            TextOf(Send("""{"id":1,"method":"tools/call","params":PARAMETERS}""".Replace("PARAMETERS", parameters))["result"]!));

    [TestMethod]
    public void ToolsList_EveryInputSchema_RefusesOtherArguments()
    {
        JsonArray tools = Send("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}""")["result"]!["tools"]!.AsArray();

        Assert.IsTrue(tools.All(tool => !(bool)tool!["inputSchema"]!["additionalProperties"]!));
    }

    [TestMethod]
    [DataRow("junk", -32700)]
    [DataRow("[]", -32600)]
    [DataRow("""{"id":1,"method":"nope"}""", -32601)]
    [DataRow("""{"id":1,"method":"tools/call","params":{"name":"nope"}}""", -32602)]
    [DataRow("""{"id":1,"method":"tools/call","params":{"name":"ask","arguments":{"query":"crash"}}}""", -32603)]
    [DataRow("""{"id":1,"method":"tools/list","params":{"_meta":{"io.modelcontextprotocol/protocolVersion":"1900-01-01"}}}""", -32022)]
    public void Run_BadMessage_GetsAnErrorAndTheServerGoesOn(string message, int code)
    {
        JsonNode[] answers = SendAll(message, """{"id":2,"method":"ping"}""");

        // A ping does not wait for a tool, so its answer can come first.
        Assert.HasCount(2, answers);
        Assert.AreEqual(code, (int)answers.Single(answer => answer["error"] is not null)["error"]!["code"]!);
        Assert.AreEqual(2, (int)answers.Single(answer => answer["result"] is not null)["id"]!);
    }

    // The first six are the lines of audit finding AF-0010, each of which ended the server.
    [TestMethod]
    [DataRow("""{"jsonrpc":"2.0","id":1,"method":"ping","method":"ping"}""")]
    [DataRow("""{"jsonrpc":"2.0","id":1,"method":"ping","a":1,"a":2}""")]
    [DataRow("""{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":1,"requestId":1}}""")]
    [DataRow("""{"jsonrpc":"2.0","id":1,"method":"\ud800"}""")]
    [DataRow("""{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":"\ud800"}}""")]
    [DataRow("""{"jsonrpc":"2.0","id":"\ud800","method":"tools/call","params":{"name":"describe","arguments":{}}}""")]
    [DataRow("""{"id":1,"method":"ping","params":{"_meta":{"a":1,"a":2}}}""")]
    [DataRow("""{"id":{"a":1,"a":2},"method":"ping"}""")]
    [DataRow("""{"id":1,"method":"ping","\udc00":1}""")]
    [DataRow("""{"id":1,"method":"tools/call","params":{"name":"ask","arguments":{"query":["\ud800"]}}}""")]
    [DataRow("""[{"id":1,"method":"ping"},{"id":3,"method":"ping","method":"ping"}]""")]
    public void Run_MessageThatCannotBeRead_GetsAnErrorAndTheServerGoesOn(string message)
    {
        JsonNode[] answers = SendAll(message, """{"id":2,"method":"ping"}""");

        Assert.HasCount(2, answers);
        Assert.AreEqual(-32600, (int)answers[0]["error"]!["code"]!);
        Assert.IsNull(answers[0]["id"]);
        Assert.AreEqual(2, (int)answers[1]["id"]!);
        Assert.AreEqual(string.Empty, _error.ToString());
    }

    // A test runner does not keep half a character in the data of a row, so it is made here.
    [TestMethod]
    public void Run_TextThatIsNotUnicode_GetsAnErrorAndTheServerGoesOn()
    {
        JsonNode[] answers = SendAll("{\"id\":1,\"method\":\"" + (char)0xD800 + "\"}", """{"id":2,"method":"ping"}""");

        Assert.AreEqual(-32700, (int)answers[0]["error"]!["code"]!);
        Assert.AreEqual(2, (int)answers[1]["id"]!);
    }

    [TestMethod]
    public void Run_MessageThatIsTooLong_GetsAnErrorAndTheServerGoesOn()
    {
        const int Longest = 4 * 1024 * 1024;
        string longest = """{"id":1,"method":"ping"}""".PadRight(Longest);

        JsonNode[] answers = SendAll(longest, longest + " ", """{"id":2,"method":"ping"}""");

        Assert.HasCount(3, answers);
        Assert.AreEqual(1, (int)answers[0]["id"]!);
        Assert.AreEqual(-32600, (int)answers[1]["error"]!["code"]!);
        Assert.AreEqual(2, (int)answers[2]["id"]!);
    }

    [TestMethod]
    public void Run_Notification_GetsNoAnswer()
    {
        Assert.IsEmpty(SendAll("""{"jsonrpc":"2.0","method":"notifications/initialized"}""", ""));
    }

    [TestMethod]
    public void Run_SeveralMessagesOnOneLine_AreAnsweredOnOneLine()
    {
        JsonNode[] lines = SendAll("""[{"id":1,"method":"ping"},{"method":"notifications/initialized"},7,{"id":2,"method":"nope"}]""");

        JsonArray answers = lines.Single().AsArray();
        Assert.HasCount(3, answers);
        Assert.IsNotNull(answers[0]!["result"]);
        Assert.AreEqual(-32600, (int)answers[1]!["error"]!["code"]!);
        Assert.AreEqual(2, (int)answers[2]!["id"]!);
    }

    [TestMethod]
    public void Run_OnlyNotificationsOnOneLine_GetNoAnswer()
    {
        Assert.IsEmpty(SendAll("""[{"method":"notifications/initialized"}]"""));
    }

    [TestMethod]
    [DataRow]
    [DataRow("--ontology", "a.ttl")]
    [DataRow("--ontology", "a.ttl", "--database")]
    [DataRow("--ontology", "a.ttl", "--database", "db", "--colour", "red")]
    public void Run_WrongOptions_PrintsTheUsage(params string[] options)
    {
        int exitCode = McpServer.Run([], options, TextReader.Null, TextWriter.Null, _error);

        Assert.AreEqual(ScOWLExitCodes.UsageError, exitCode);
        Assert.StartsWith("Usage: scowl-mcp", _error.ToString());
    }

    [TestMethod]
    [Timeout(60_000)]
    public void Run_CancelledCall_StopsWithoutAnAnswerWhileOthersAreAnswered()
    {
        using Conversation conversation = new(_error);

        conversation.Say("""{"id":1,"method":"tools/call","params":{"name":"ask","arguments":{"query":"wait"}}}""");
        conversation.Say("""{"id":2,"method":"ping"}""");
        Assert.AreEqual(2, (int)conversation.Hear()["id"]!);

        conversation.Say("""{"method":"notifications/cancelled","params":{"requestId":1,"reason":"It takes too long."}}""");
        conversation.Say("""{"id":3,"method":"tools/call","params":{"name":"ask","arguments":{"query":"next"}}}""");
        Assert.AreEqual(3, (int)conversation.Hear()["id"]!);
        Assert.IsNull(conversation.End());
        Assert.AreEqual(string.Empty, _error.ToString());
    }

    [TestMethod]
    [Timeout(60_000)]
    public void Run_CallCancelledBeforeItsTurn_NeverStarts()
    {
        using Conversation conversation = new(_error);

        conversation.Say("""{"id":1,"method":"tools/call","params":{"name":"ask","arguments":{"query":"wait"}}}""");
        conversation.Say("""{"id":"1","method":"tools/call","params":{"name":"ask","arguments":{"query":"wait"}}}""");
        conversation.Say("""{"method":"notifications/cancelled","params":{"requestId":"1"}}""");
        conversation.Say("""{"method":"notifications/cancelled","params":{"requestId":1}}""");
        conversation.Say("""{"id":2,"method":"tools/call","params":{"name":"ask","arguments":{"query":"next"}}}""");

        Assert.AreEqual(2, (int)conversation.Hear()["id"]!);
        Assert.IsNull(conversation.End());
    }

    [TestMethod]
    [DataRow("""{"method":"notifications/cancelled"}""")]
    [DataRow("""{"method":"notifications/cancelled","params":{"requestId":99}}""")]
    [DataRow("""{"method":"notifications/cancelled","params":7}""")]
    public void Run_CancellationOfNothing_IsIgnored(string message) =>
        Assert.AreEqual(1, (int)Send(message + "\n" + """{"id":1,"method":"ping"}""")["id"]!);

    // Audit finding AF-0014: the server went on with the question, for as long as that took.
    [TestMethod]
    [Timeout(60_000)]
    public void Run_InputEndsDuringAQuestion_StopsItAndEnds()
    {
        using Conversation conversation = new(_error);

        conversation.Say("""{"id":1,"method":"tools/call","params":{"name":"ask","arguments":{"query":"wait"}}}""");
        conversation.Started.Wait();

        Assert.IsNull(conversation.End());
        Assert.Contains("the input has ended", _error.ToString());
    }

    [TestMethod]
    [Timeout(60_000)]
    public void Run_InputEndsWhileACallWaitsForItsTurn_NeverStartsIt()
    {
        using Conversation conversation = new(_error);

        conversation.Say("""{"id":1,"method":"tools/call","params":{"name":"ask","arguments":{"query":"wait"}}}""");
        conversation.Say("""{"id":2,"method":"tools/call","params":{"name":"ask","arguments":{"query":"next"}}}""");

        Assert.IsNull(conversation.End());
    }

    private static string TextOf(JsonNode result) => (string)result["content"]![0]!["text"]!;

    private JsonNode Call(string tool, string arguments) =>
        Send("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"TOOL","arguments":ARGUMENTS}}""".Replace("TOOL", tool).Replace("ARGUMENTS", arguments))["result"]!;

    private JsonNode Send(string message) => SendAll(message).Single();

    private JsonNode[] SendAll(params string[] messages)
    {
        using StringWriter output = new();
        string[] options = ["--ontology", "a.ttl", "--database", "db", "--connection", "here"];

        McpServer.Run([new FakeCommand("ask"), new FakeCommand("describe"), new FakeCommand("explain"), new FakeCommand("draft"), new FakeCommand("coverage")], options, new StringReader(string.Join('\n', messages)), output, _error, Timeout.InfiniteTimeSpan);

        return output.ToString()
            .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => JsonNode.Parse(line)!)
            .ToArray();
    }

    /// <summary>Talks to a server that is running, as an agent does.</summary>
    private sealed class Conversation : IDisposable
    {
        private readonly AnonymousPipeServerStream _toServer = new(PipeDirection.Out);
        private readonly AnonymousPipeServerStream _fromServer = new(PipeDirection.In);
        private readonly StreamWriter _mouth;
        private readonly StreamReader _ear;
        private readonly Thread _server;

        /// <summary>Gets what is set once a question that waits has started.</summary>
        internal ManualResetEventSlim Started { get; } = new();

        internal Conversation(TextWriter error)
        {
            _mouth = new StreamWriter(_toServer) { AutoFlush = true };
            _ear = new StreamReader(_fromServer);
            StreamReader input = new(new AnonymousPipeClientStream(PipeDirection.In, _toServer.ClientSafePipeHandle));
            StreamWriter output = new(new AnonymousPipeClientStream(PipeDirection.Out, _fromServer.ClientSafePipeHandle)) { AutoFlush = true };
            _server = new Thread(() =>
            {
                using (input)
                using (output)
                {
                    McpServer.Run([new FakeCommand("ask", Started)], ["--ontology", "a.ttl", "--database", "db"], input, output, error);
                }
            })
            { IsBackground = true };
            _server.Start();
        }

        public void Dispose()
        {
            _mouth.Dispose();
            _ear.Dispose();
        }

        internal void Say(string message) => _mouth.WriteLine(message);

        internal JsonNode Hear() => JsonNode.Parse(_ear.ReadLine()!)!;

        /// <summary>Says nothing more, and gives what the server still answers.</summary>
        internal string? End()
        {
            _mouth.Dispose();
            _server.Join();
            return _ear.ReadLine();
        }
    }

    private sealed class FakeCommand(string name, ManualResetEventSlim? started = null) : IScOWLCommand
    {
        public string Name => name;

        public string Summary => "For tests";

        public int Run(ScOWLInvocation invocation)
        {
            switch (invocation.Arguments[^1])
            {
                case "wait":
                    started?.Set();
                    _ = invocation.Cancellation.WaitHandle.WaitOne();
                    throw new OperationCanceledException(invocation.Cancellation);
                case "crash":
                    throw new InvalidOperationException("A mistake in a command.");
                case "fail":
                    invocation.Error.Write("it failed");
                    return ScOWLExitCodes.Failure;
                case "warn":
                    invocation.Error.Write("warning: something is left out");
                    goto default;
                default:
                    invocation.Output.Write(string.Join('|', invocation.Arguments));
                    return ScOWLExitCodes.Success;
            }
        }
    }
}
