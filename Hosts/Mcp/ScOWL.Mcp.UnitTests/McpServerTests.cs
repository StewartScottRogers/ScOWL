using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using ScOWL.Cli;
using ScOWL.Command.Abstractions;
using ScOWL.Composition;

namespace ScOWL.Mcp;

[TestClass]
public sealed class McpServerTests
{
    // A file that is never there, so that the switch of the computer that runs the tests changes nothing.
    private static readonly string NoSwitch = Path.Combine(Path.GetTempPath(), "scowl-no-such-switch");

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
        conversation.Started.Wait();
        conversation.Say("""{"id":"1","method":"tools/call","params":{"name":"ask","arguments":{"query":"never"}}}""");
        conversation.Say("""{"method":"notifications/cancelled","params":{"requestId":"1"}}""");
        conversation.Say("""{"method":"notifications/cancelled","params":{"requestId":1}}""");
        conversation.Say("""{"id":2,"method":"tools/call","params":{"name":"ask","arguments":{"query":"next"}}}""");

        Assert.AreEqual(2, (int)conversation.Hear()["id"]!);
        Assert.IsNull(conversation.End());
        CollectionAssert.AreEqual(new[] { "wait", "next" }, conversation.Runs.ToArray());
    }

    // Audit finding AF-0012: a listener stands in for a PostgreSQL server that says nothing, or nothing after the sign-in.
    // Connecting alone gives up after 15 seconds, and reading the tables never did.
    [TestMethod]
    [Timeout(60_000)]
    [DataRow("ask", """{"query":"SELECT ?name { ?s <http://example.com/name> ?name }"}""", false)]
    [DataRow("ask", """{"query":"SELECT ?name { ?s <http://example.com/name> ?name }"}""", true)]
    [DataRow("coverage", "{}", false)]
    [DataRow("coverage", "{}", true)]
    [DataRow("draft", "{}", false)]
    [DataRow("draft", "{}", true)]
    [DataRow("explain", """{"query":"SELECT ?name { ?s <http://example.com/name> ?name }"}""", false)]
    [DataRow("explain", """{"query":"SELECT ?name { ?s <http://example.com/name> ?name }"}""", true)]
    public void Run_CancelledCallToASilentServer_Ends(string tool, string arguments, bool signsIn)
    {
        string ontology = Path.GetTempFileName() + ".ttl";
        File.WriteAllText(ontology, """
            @prefix ex: <http://example.com/> . @prefix rr: <http://www.w3.org/ns/r2rml#> .
            ex:S rr:logicalTable [ rr:tableName "Store" ] ; rr:subjectMap [ rr:template "x:/{ID}" ] ;
                rr:predicateObjectMap [ rr:predicate ex:name ; rr:objectMap [ rr:column "Name" ] ] .
            """);
        try
        {
            using SilentServer server = new(signsIn);
            string[] options = ["--ontology", ontology, "--database", "postgresql", "--connection", $"Host=127.0.0.1;Port={server.Port};Username=me;Password=secret;SslMode=disable"];
            using Conversation conversation = new(_error, CommandCatalogue.All, options);

            conversation.Say("""{"id":1,"method":"tools/call","params":{"name":"TOOL","arguments":ARGUMENTS}}""".Replace("TOOL", tool).Replace("ARGUMENTS", arguments));
            server.IsAsked.Wait();
            Stopwatch time = Stopwatch.StartNew();
            conversation.Say("""{"method":"notifications/cancelled","params":{"requestId":1}}""");
            conversation.Say("""{"id":2,"method":"tools/call","params":{"name":"describe","arguments":{}}}""");

            // The tools take turns, so this answer says that the cancelled call has ended.
            Assert.AreEqual(2, (int)conversation.Hear()["id"]!);
            Assert.IsLessThan(12, time.Elapsed.TotalSeconds);
            Assert.IsNull(conversation.End());
            Assert.AreEqual(string.Empty, _error.ToString());
        }
        finally
        {
            File.Delete(ontology);
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(false)]
    [DataRow(true)]
    public void Run_QuestionThatTakesTooLong_IsStoppedAndSaysSo(bool signsIn)
    {
        string ontology = Path.GetTempFileName() + ".ttl";
        File.WriteAllText(ontology, """
            @prefix ex: <http://example.com/> . @prefix rr: <http://www.w3.org/ns/r2rml#> .
            ex:S rr:logicalTable [ rr:tableName "Store" ] ; rr:subjectMap [ rr:template "x:/{ID}" ] ;
                rr:predicateObjectMap [ rr:predicate ex:name ; rr:objectMap [ rr:column "Name" ] ] .
            """);
        try
        {
            using SilentServer server = new(signsIn);
            string[] options = ["--ontology", ontology, "--database", "postgresql", "--connection", $"Host=127.0.0.1;Port={server.Port};Username=me;Password=secret;SslMode=disable", "--timeout", "1"];
            using Conversation conversation = new(_error, CommandCatalogue.All, options);

            conversation.Say("""{"id":1,"method":"tools/call","params":{"name":"ask","arguments":{"query":"SELECT ?name { ?s <http://example.com/name> ?name }"}}}""");
            JsonNode result = conversation.Hear()["result"]!;

            Assert.IsTrue((bool)result["isError"]!);
            Assert.Contains("the question took longer than 1 second and was stopped.", TextOf(result));

            // The other tools still work.
            conversation.Say("""{"id":2,"method":"tools/call","params":{"name":"describe","arguments":{}}}""");
            Assert.IsFalse((bool)conversation.Hear()["result"]!["isError"]!);
            Assert.IsNull(conversation.End());
        }
        finally
        {
            File.Delete(ontology);
        }
    }

    // It fills the thread pool, so no other test runs beside it.
    [TestMethod]
    [DoNotParallelize]
    public void Run_ToolOverItsTimeWhileThePoolIsBusy_SaysThatItTookTooLong()
    {
        // Not disposed: work that is still queued when the test ends waits on it then.
        ManualResetEventSlim release = new();
        ThreadPool.GetMaxThreads(out int workers, out int completions);
        int most = Math.Max(ThreadPool.ThreadCount, Environment.ProcessorCount);
        Assert.IsTrue(ThreadPool.SetMaxThreads(most, completions));
        try
        {
            for (int i = 0; i < most * 2; i++)
            {
                _ = ThreadPool.QueueUserWorkItem(_ => release.Wait(TimeSpan.FromSeconds(30)));
            }

            // The threads need a moment to take the work.
            Thread.Sleep(2000);
            using Conversation conversation = new(_error, [new FakeCommand("describe")], ["--ontology", "a.ttl", "--database", "db", "--timeout", "1"]);

            string late = TextOf(Call(conversation, 1, "describe", "late"));

            Assert.StartsWith("'describe' took longer than 1 second and was stopped.", late);
            Assert.IsNull(conversation.End());
        }
        finally
        {
            release.Set();
            _ = ThreadPool.SetMaxThreads(workers, completions);
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public void Run_ToolOverItsTime_IsStoppedAndTheNextCallIsAnswered()
    {
        using Conversation conversation = new(_error, [new FakeCommand("describe")], ["--ontology", "a.ttl", "--database", "db", "--timeout", "1"]);

        string late = TextOf(Call(conversation, 1, "describe", "wait"));
        JsonNode next = Call(conversation, 2, "describe", "next");

        Assert.StartsWith("'describe' took longer than 1 second and was stopped.", late);
        Assert.IsFalse((bool)next["isError"]!);
        Assert.IsNull(conversation.End());
    }

    [TestMethod]
    [Timeout(60_000)]
    public void Run_ToolsThatHang_AreLeftBehindAndThenTurnedOff()
    {
        using ManualResetEventSlim over = new();
        using Conversation conversation = new(_error, [new FakeCommand("describe", over)], ["--ontology", "a.ttl", "--database", "db", "--timeout", "1"], timeToStop: TimeSpan.FromSeconds(1));
        try
        {
            Assert.Contains("did not stop", TextOf(Call(conversation, 1, "describe", "hang")));
            Assert.IsFalse((bool)Call(conversation, 2, "describe", "next")["isError"]!);
            _ = Call(conversation, 3, "describe", "hang");
            _ = Call(conversation, 4, "describe", "hang");

            Assert.StartsWith("ScOWL is off line: its tools have failed 3 times", TextOf(Call(conversation, 5, "describe", "next")));
            Assert.IsNull(conversation.End());
        }
        finally
        {
            over.Set();
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public void Run_ToolsThatCrash_AnswerTheNextCallAndThenGoOffLine()
    {
        using Conversation conversation = new(_error, [new FakeCommand("describe")]);

        conversation.Say(CallOf(1, "describe", "crash"));
        Assert.AreEqual(-32603, (int)conversation.Hear()["error"]!["code"]!);
        Assert.IsFalse((bool)Call(conversation, 2, "describe", "next")["isError"]!);
        conversation.Say(CallOf(3, "describe", "crash"));
        _ = conversation.Hear();
        conversation.Say(CallOf(4, "describe", "crash"));
        _ = conversation.Hear();

        Assert.StartsWith("ScOWL is off line:", TextOf(Call(conversation, 5, "describe", "next")));
        conversation.Say("""{"id":6,"method":"ping"}""");
        Assert.AreEqual(6, (int)conversation.Hear()["id"]!);
        Assert.IsNull(conversation.End());
    }

    [TestMethod]
    [Timeout(60_000)]
    public void Run_SwitchThatTurnsToolsOff_SaysSoAndRunsNothing()
    {
        string offSwitch = Path.GetTempFileName();
        try
        {
            using Conversation conversation = new(_error, [new FakeCommand("describe")], offSwitch: offSwitch);

            JsonNode off = Call(conversation, 1, "describe", "next");
            File.Delete(offSwitch);
            JsonNode on = Call(conversation, 2, "describe", "next");

            Assert.IsTrue((bool)off["isError"]!);
            Assert.StartsWith($"ScOWL is off line: the file {offSwitch} turns it off.", TextOf(off));
            Assert.IsFalse((bool)on["isError"]!);
            Assert.IsNull(conversation.End());
        }
        finally
        {
            File.Delete(offSwitch);
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public void Run_OntologyAndDatabaseThatCannotBeOpened_StillAnswersAndSaysWhy()
    {
        string ontology = Path.GetTempFileName() + ".ttl";
        string missing = ontology + ".none.ttl";
        File.WriteAllText(ontology, "@prefix ex: <http://example.com/> .");
        try
        {
            using Conversation noOntology = new(_error, CommandCatalogue.All, ["--ontology", missing, "--database", "sqlite", "--connection", "x.db"]);
            noOntology.Say("""{"id":0,"method":"initialize","params":{}}""");
            Assert.IsNotNull(noOntology.Hear()["result"]);
            string unread = TextOf(Call(noOntology, 1, "describe", null));
            Assert.Contains(missing, unread);
            Assert.IsNull(noOntology.End());

            using Conversation noDatabase = new(_error, CommandCatalogue.All, ["--ontology", ontology, "--database", "sqlite", "--connection", $"Data Source={missing}"]);
            string unopened = TextOf(Call(noDatabase, 1, "coverage", null));
            Assert.Contains("The sqlite database cannot be opened:", unopened);
            Assert.IsNull(noDatabase.End());
        }
        finally
        {
            File.Delete(ontology);
        }
    }

    private static string CallOf(int id, string tool, string? text) =>
        new JsonObject
        {
            ["id"] = id,
            ["method"] = "tools/call",
            ["params"] = new JsonObject
            {
                ["name"] = tool,
                ["arguments"] = text is null ? new JsonObject() : new JsonObject { [tool == "describe" ? "name" : "query"] = text },
            },
        }.ToJsonString();

    private static JsonNode Call(Conversation conversation, int id, string tool, string? text)
    {
        conversation.Say(CallOf(id, tool, text));
        return conversation.Hear()["result"]!;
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

        McpServer.Run([new FakeCommand("ask"), new FakeCommand("describe"), new FakeCommand("explain"), new FakeCommand("draft"), new FakeCommand("coverage")], options, new StringReader(string.Join('\n', messages)), output, _error, Timeout.InfiniteTimeSpan, NoSwitch);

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

        /// <summary>Gets the last argument of each command that the usual fake ran, in order.</summary>
        internal ConcurrentQueue<string> Runs { get; } = new();

        internal Conversation(TextWriter error, IReadOnlyList<IScOWLCommand>? commands = null, string[]? options = null, string? offSwitch = null, TimeSpan? timeToStop = null)
        {
            commands ??= [new FakeCommand("ask", Started, Runs)];
            options ??= ["--ontology", "a.ttl", "--database", "db"];
            _mouth = new StreamWriter(_toServer) { AutoFlush = true };
            _ear = new StreamReader(_fromServer);
            StreamReader input = new(new AnonymousPipeClientStream(PipeDirection.In, _toServer.ClientSafePipeHandle));
            StreamWriter output = new(new AnonymousPipeClientStream(PipeDirection.Out, _fromServer.ClientSafePipeHandle)) { AutoFlush = true };
            _server = new Thread(() =>
            {
                using (input)
                using (output)
                {
                    McpServer.Run(commands, options, input, output, error, TimeSpan.FromSeconds(1), offSwitch ?? NoSwitch, timeToStop ?? TimeSpan.FromSeconds(45));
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

    /// <summary>Takes connections, and says nothing on them but, if asked to, that the sign-in on the first has worked.</summary>
    private sealed class SilentServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly List<TcpClient> _clients = [];
        private readonly Thread _thread;

        internal SilentServer(bool signsIn)
        {
            _listener.Start();
            _thread = new Thread(() => Serve(signsIn)) { IsBackground = true };
            _thread.Start();
        }

        internal int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        /// <summary>Gets what is set once the client waits for an answer that never comes.</summary>
        internal ManualResetEventSlim IsAsked { get; } = new();

        public void Dispose()
        {
            _listener.Stop();
            _thread.Join();
            _clients.ForEach(client => client.Dispose());
        }

        private void Serve(bool signsIn)
        {
            try
            {
                TcpClient first = _listener.AcceptTcpClient();
                _clients.Add(first);
                NetworkStream stream = first.GetStream();
                Read(stream);
                if (signsIn)
                {
                    // PostgreSQL's messages for "the sign-in worked" and "ready for a question".
                    stream.Write([(byte)'R', 0, 0, 0, 8, 0, 0, 0, 0, (byte)'Z', 0, 0, 0, 5, (byte)'I']);

                    // The question starts with the kind of its first message.
                    _ = stream.ReadByte();
                }

                IsAsked.Set();

                // Such as the request to stop, which gets no answer either.
                while (true)
                {
                    _clients.Add(_listener.AcceptTcpClient());
                }
            }
            catch (Exception exception) when (exception is SocketException or IOException)
            {
                // The test is over.
            }
        }

        // The first message has no kind, only its length.
        private static void Read(NetworkStream stream)
        {
            byte[] length = new byte[4];
            stream.ReadExactly(length);
            stream.ReadExactly(new byte[BinaryPrimitives.ReadInt32BigEndian(length) - 4]);
        }
    }

    private sealed class FakeCommand(string name, ManualResetEventSlim? started = null, ConcurrentQueue<string>? runs = null) : IScOWLCommand
    {
        public string Name => name;

        public string Summary => "For tests";

        public int Run(ScOWLInvocation invocation)
        {
            runs?.Enqueue(invocation.Arguments[^1]);
            switch (invocation.Arguments[^1])
            {
                case "wait":
                    started?.Set();
                    _ = invocation.Cancellation.WaitHandle.WaitOne();
                    throw new OperationCanceledException(invocation.Cancellation);
                case "hang":
                    _ = started!.Wait(TimeSpan.FromSeconds(60));
                    return ScOWLExitCodes.Success;
                // Ends by itself after its time limit, with an error of its own, as a database that gives no answer does.
                case "late":
                    using (ManualResetEventSlim never = new())
                    {
                        _ = never.Wait(TimeSpan.FromSeconds(4));
                    }

                    invocation.Error.Write("the database did not answer");
                    return ScOWLExitCodes.Failure;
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
