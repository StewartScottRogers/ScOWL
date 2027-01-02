using ScOWL.Command.Abstractions;
using ScOWL.Databases.Abstractions;
using ScOWL.Formats.Turtle;
using ScOWL.Foundation;

namespace ScOWL.Commands;

[TestClass]
public sealed class OntologyCommandTests
{
    private const string Prefixes = "@prefix ex: <http://example.com/> . @prefix rr: <http://www.w3.org/ns/r2rml#> . @prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> . @prefix owl: <http://www.w3.org/2002/07/owl#> . ";
    private const string Query = "SELECT ?s ?name { ?s <http://example.com/name> ?name }";

    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly FakeFiles _files = new();
    private readonly FakeDatabase _database = new();
    private string? _connectionVariable;

    [TestInitialize]
    public void AddFiles()
    {
        _files.Add("shop/meaning.ttl", Prefixes + """
            ex:Store a owl:Class ; rdfs:label "Store" ; rdfs:comment "A shop." ; rdfs:subClassOf ex:Party .
            ex:name a owl:DatatypeProperty ; rdfs:domain ex:Party ; rdfs:range rdfs:Literal ; rdfs:comment "Its name." .
            """);
        _files.Add("shop/tables.ttl", Prefixes + """
            ex:S rr:logicalTable [ rr:tableName "Sales.Store" ] ; rr:subjectMap [ rr:template "x:/{ID}" ; rr:class ex:Store ] ;
                rr:predicateObjectMap [ rr:predicate ex:name ; rr:objectMap [ rr:column "Name" ] ] .
            """);
    }

    [TestMethod]
    public void Describe_Table_SaysWhatItMeans()
    {
        Assert.AreEqual(ScOWLExitCodes.Success, Describe("sales.store", "--ontology", "shop"));

        string[] expected =
        [
            "Store  <http://example.com/Store>",
            "  A shop.",
            "  In the database: Sales.Store",
            "  Kind of: Party",
            "  - name  <http://example.com/name>: Literal  Its name.",
        ];
        CollectionAssert.AreEqual(expected, OutputLines());
    }

    [TestMethod]
    public void Describe_NoName_ListsEveryClass()
    {
        Assert.AreEqual(ScOWLExitCodes.Success, Describe("--ontology", "shop/meaning.ttl", "--ontology", "shop/tables.ttl"));

        CollectionAssert.AreEqual(new[] { "Party  (Sales.Store)", "Store  (Sales.Store)" }, OutputLines());
    }

    [TestMethod]
    public void Describe_ClassWithoutATable_SaysSoAndListsItsKinds()
    {
        Assert.AreEqual(ScOWLExitCodes.Success, Describe("Party", "--ontology", "shop/meaning.ttl"));

        Assert.Contains("not linked to a table", _output.ToString());
        Assert.Contains("Kinds of it: Store", _output.ToString());
    }

    [TestMethod]
    public void Describe_Property_SaysWhereItsValuesAre()
    {
        Assert.AreEqual(ScOWLExitCodes.Success, Describe("NAME", "--ontology", "shop"));

        string[] expected =
        [
            "name  <http://example.com/name>",
            "  Its name.",
            "  In the database: Sales.Store (Name)",
            "  Property of: Party",
            "  Its value: Literal",
        ];
        CollectionAssert.AreEqual(expected, OutputLines());
    }

    [TestMethod]
    [DataRow("owns", "In the database: Sales.Store (OwnerID, read backwards)")]
    [DataRow("owner", "In the database: Sales.Store (OwnerID)")]
    [DataRow("Owned", "In the database: Sales.Store")]
    [DataRow("Person", "In the database: Sales.Store (OwnerID)")]
    [DataRow("Seller", "In the database: Sales.Store (OwnerID)")]
    [DataRow("Holding", "In the database: Sales.Store")]
    public void Describe_TablesFromInverseDomainAndRange_AreNamed(string name, string expected)
    {
        AddOwners();

        Assert.AreEqual(ScOWLExitCodes.Success, Describe(name, "--ontology", "shop", "--ontology", "owners.ttl"), _error.ToString());

        Assert.AreEqual("  " + expected, OutputLines()[2]);
    }

    [TestMethod]
    public void Describe_NoName_ListsTheTablesFromDomainAndRange()
    {
        AddOwners();

        Assert.AreEqual(ScOWLExitCodes.Success, Describe("--ontology", "shop", "--ontology", "owners.ttl"));

        string[] expected =
        [
            "Holding  (Sales.Store)",
            "Owned  (Sales.Store)",
            "Party  (Sales.Store)",
            "Person  (Sales.Store)",
            "Seller  (Sales.Store)",
            "Store  (Sales.Store)",
        ];
        CollectionAssert.AreEqual(expected, OutputLines());
    }

    [TestMethod]
    public void Describe_TableWhoseClassComesFromADomain_FindsIt()
    {
        _files.Add("plain.ttl", Prefixes + """
            ex:driver rdfs:domain ex:Vehicle .
            ex:T rr:logicalTable [ rr:tableName "Truck" ] ; rr:subjectMap [ rr:template "x:/{ID}" ] ;
                rr:predicateObjectMap [ rr:predicate ex:driver ; rr:objectMap [ rr:column "Driver" ] ] .
            """);

        Assert.AreEqual(ScOWLExitCodes.Success, Describe("truck", "--ontology", "plain.ttl"), _error.ToString());

        Assert.AreEqual("  In the database: Truck", OutputLines()[2]);
    }

    [TestMethod]
    public void Describe_PropertyThatIsATextReadBackwards_IsNotLinked()
    {
        _files.Add("inverse.ttl", Prefixes + "ex:nameOf owl:inverseOf ex:name .");

        Assert.AreEqual(ScOWLExitCodes.Success, Describe("nameOf", "--ontology", "shop/tables.ttl", "--ontology", "inverse.ttl"));

        Assert.Contains("not linked to a column", _output.ToString());
    }

    [TestMethod]
    public void Describe_PropertyThatIsALink_NamesTheColumnsOfItsRow()
    {
        _files.Add("links.ttl", Prefixes + """
            ex:O rr:logicalTable [ rr:tableName "Order" ] ; rr:subjectMap [ rr:template "x:/{ID}" ] ;
                rr:predicateObjectMap [ rr:predicate ex:soldBy ; rr:objectMap [ rr:template "x:/{Region}/{StoreID}" ] ] ;
                rr:predicateObjectMap [ rr:predicate ex:soldBy ; rr:objectMap [ rr:parentTriplesMap ex:S ; rr:joinCondition [ rr:child "ShopID" ; rr:parent "ID" ] ] ] .
            """);

        Assert.AreEqual(ScOWLExitCodes.Success, Describe("soldBy", "--ontology", "shop", "--ontology", "links.ttl"), _error.ToString());

        Assert.Contains("In the database: Order (Region, StoreID), Order (ShopID)", _output.ToString());
    }

    [TestMethod]
    [DataRow("Store")]
    [DataRow("Sales.Store")]
    public void Describe_ClassThatOnlyALinkNames_SaysThatNothingExplainsIt(string name)
    {
        Assert.AreEqual(ScOWLExitCodes.Success, Describe(name, "--ontology", "shop/tables.ttl"));

        string[] expected = ["Store  <http://example.com/Store>", "  The ontology files give no description of it.", "  In the database: Sales.Store"];
        CollectionAssert.AreEqual(expected, OutputLines());
    }

    [TestMethod]
    [DataRow("rdfs:label \"Customer\" ; rdfs:comment \"Buys.\"", "Customer")]
    [DataRow("a owl:Class ; rdfs:label \"Customer\", \"Buyer\" ; rdfs:comment \"Buys.\"", "customer")]
    [DataRow("a owl:Class ; rdfs:label \"Customer\"@en, \"Klant\"@nl ; rdfs:comment \"Buys.\"", "Klant")]
    public void Describe_AnyLabelOfAClass_FindsIt(string statements, string name)
    {
        _files.Add("cust.ttl", Prefixes + """ex:C rr:logicalTable [ rr:tableName "Cust" ] ; rr:subjectMap [ rr:template "y:/{ID}" ; rr:class ex:Cu ] .""");
        _files.Add("labels.ttl", Prefixes + $"ex:Cu {statements} .");

        Assert.AreEqual(ScOWLExitCodes.Success, Describe(name, "--ontology", "cust.ttl", "--ontology", "labels.ttl"));

        Assert.Contains("<http://example.com/Cu>", OutputLines()[0]);
        Assert.AreEqual("  Buys.", OutputLines()[1]);
        Assert.AreEqual("  In the database: Cust", OutputLines()[2]);
    }

    [TestMethod]
    public void Describe_NoNameAndOnlyLinks_ListsTheLinkedClasses()
    {
        Assert.AreEqual(ScOWLExitCodes.Success, Describe("--ontology", "shop/tables.ttl"));

        CollectionAssert.AreEqual(new[] { "Store  (Sales.Store)" }, OutputLines());
    }

    [TestMethod]
    public void Describe_TableWithoutAClass_SaysWhatIsMissing()
    {
        _files.Add("plain.ttl", Prefixes + """ex:T rr:logicalTable [ rr:tableName "Truck" ] ; rr:subjectMap [ rr:template "x:/{ID}" ] .""");

        Assert.AreEqual(ScOWLExitCodes.Failure, Describe("truck", "--ontology", "plain.ttl"));

        Assert.Contains("link the table 'truck', but do not say which class", _error.ToString());
    }

    [TestMethod]
    [DataRow(1, "say nothing about 'Truck'", "Truck", "--ontology", "shop")]
    [DataRow(1, "None of them links a table", "Sales.Store", "--ontology", "shop/meaning.ttl")]
    [DataRow(1, "There are no ontology files in empty", "--ontology", "empty")]
    [DataRow(2, "--ontology is missing", "Store")]
    [DataRow(2, "unexpected argument 'extra'", "Store", "extra")]
    [DataRow(2, "unknown option '--colour'", "--colour", "red")]
    [DataRow(2, "--ontology needs a value", "--ontology")]
    public void Describe_Problem_IsExplained(int exitCode, string expected, params string[] arguments)
    {
        Assert.AreEqual(exitCode, Describe(arguments));

        Assert.StartsWith("scowl describe: ", _error.ToString());
        Assert.Contains(expected, _error.ToString());
        Assert.AreEqual(string.Empty, _output.ToString());
    }

    [TestMethod]
    public void Ask_Csv_QuotesWhereNeeded()
    {
        _database.Rows = [["1", "Plain"], ["2", "a \"b\", c"]];

        Assert.AreEqual(ScOWLExitCodes.Success, Ask("--connection", "here", "--query", Query));

        Assert.AreEqual("s,name\r\nx:/1,Plain\r\nx:/2,\"a \"\"b\"\", c\"\r\n", _output.ToString());
        Assert.AreEqual("here", _database.Connection);
        Assert.IsTrue(_database.IsDisposed);
    }

    [TestMethod]
    public void Ask_Json_IsValidAndKeepsTheKinds()
    {
        _database.Rows = [["1", "a \"b\""], ["2", 5L]];

        Assert.AreEqual(ScOWLExitCodes.Success, Ask("--connection", "here", "--format", "json", "--query", Query));

        using System.Text.Json.JsonDocument json = System.Text.Json.JsonDocument.Parse(_output.ToString());
        System.Text.Json.JsonElement bindings = json.RootElement.GetProperty("results").GetProperty("bindings");
        Assert.AreEqual("uri", bindings[0].GetProperty("s").GetProperty("type").GetString());
        Assert.AreEqual("a \"b\"", bindings[0].GetProperty("name").GetProperty("value").GetString());
        Assert.AreEqual("http://www.w3.org/2001/XMLSchema#integer", bindings[1].GetProperty("name").GetProperty("datatype").GetString());
    }

    [TestMethod]
    [DataRow("csv", "n,m\r\n0,\r\n")]
    [DataRow("json", "{\"n\":{\"type\":\"literal\",\"value\":\"0\",\"datatype\":\"http://www.w3.org/2001/XMLSchema#integer\"}}")]
    public void Ask_MissingValue_IsLeftOut(string format, string expected)
    {
        _database.Rows = [[0L, null]];

        Ask("--connection", "here", "--format", format, "--query", "SELECT (COUNT(*) AS ?n) (MIN(?v) AS ?m) { ?s <http://example.com/name> ?v }");

        Assert.Contains(expected, _output.ToString());
    }

    [TestMethod]
    [DataRow("csv")]
    [DataRow("json")]
    public void Ask_DatabaseRefusesTheQuestion_PrintsNothing(string format)
    {
        _database.Refusal = "No such table.";

        Assert.AreEqual(ScOWLExitCodes.Failure, Ask("--connection", "here", "--format", format, "--query", Query));

        Assert.AreEqual(string.Empty, _output.ToString());
        Assert.Contains("No such table.", _error.ToString());
    }

    [TestMethod]
    public void Ask_MostAnswers_SaysThatThereAreMore()
    {
        _database.Rows = [["1", "a"], ["2", "b"], ["3", "c"]];

        Assert.AreEqual(ScOWLExitCodes.Success, Ask("--connection", "here", "--most-answers", "2", "--query", Query));

        Assert.HasCount(3, _output.ToString().Split("\r\n", StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains("there are more answers. These are the first 2.", _error.ToString());
    }

    [TestMethod]
    public void Ask_QueryFileAndConnectionVariable_AreRead()
    {
        _files.Add("question.rq", Query);
        _connectionVariable = "from the variable";

        Assert.AreEqual(ScOWLExitCodes.Success, Ask("--query-file", "question.rq"), _error.ToString());

        Assert.AreEqual("from the variable", _database.Connection);
    }

    [TestMethod]
    [DataRow("give either --query or --query-file", "--connection", "x")]
    [DataRow("--connection is missing", "--query", Query)]
    [DataRow("unknown format 'xml'", "--query", Query, "--format", "xml")]
    [DataRow("needs a whole number, not 'many'", "--query", Query, "--most-answers", "many")]
    [DataRow("--query can be given only once", "--query", Query, "--query", Query)]
    [DataRow("unexpected argument 'extra'", "extra")]
    public void Ask_WrongCommandLine_IsAUsageError(string expected, params string[] arguments)
    {
        Assert.AreEqual(ScOWLExitCodes.UsageError, Ask(arguments));

        Assert.Contains(expected, _error.ToString());
    }

    [TestMethod]
    public void Ask_UnknownDatabase_ListsTheSupportedOnes()
    {
        Assert.AreEqual(ScOWLExitCodes.UsageError, Run(CreateAsk(), "--ontology", "shop", "--database", "dbase", "--connection", "x", "--query", Query));

        Assert.Contains("unknown database 'dbase'. Supported: fake.", _error.ToString());
    }

    [TestMethod]
    public void Ask_QuestionThatTakesTooLong_IsStoppedAndSaysSo()
    {
        _database.IsSlow = true;

        Assert.AreEqual(ScOWLExitCodes.Failure, Ask("--connection", "x", "--query", Query, "--timeout", "1"), _error.ToString());

        Assert.Contains("the question took longer than 1 second and was stopped.", _error.ToString());
    }

    [TestMethod]
    [DataRow("0")]
    [DataRow("-1")]
    [DataRow("soon")]
    public void Ask_TimeLimitThatIsNoNumberOfSeconds_IsRefused(string timeout)
    {
        Assert.AreEqual(ScOWLExitCodes.UsageError, Ask("--connection", "x", "--query", Query, "--timeout", timeout));

        Assert.Contains("--timeout needs a number of seconds", _error.ToString());
    }

    [TestMethod]
    public void Test_QuestionThatTakesTooLong_IsWrongAndTheNextIsStillAsked()
    {
        _database.IsSlow = true;
        _files.Add("saved/first.rq", Query);
        _files.Add("saved/second.rq", Query);

        Assert.AreEqual(ScOWLExitCodes.Failure, Run(new TestCommand([new TurtleReader()], _files, [_database], _ => null), "--ontology", "shop", "--database", "fake", "--connection", "x", "--questions", "saved", "--timeout", "1"));

        CollectionAssert.AreEqual(
            new[]
            {
                "WRONG  saved/first.rq", "       the question took longer than 1 second and was stopped.",
                "WRONG  saved/second.rq", "       the question took longer than 1 second and was stopped.",
                "0 of 2 questions have the expected answer.",
            },
            OutputLines());
    }

    [TestMethod]
    public void Check_ColumnThatIsNotThere_IsNamed()
    {
        _database.Columns = [new DatabaseColumn(new TableName("SALES", "store"), "id", "int")];

        Assert.AreEqual(ScOWLExitCodes.Failure, Check("--connection", "x"));

        CollectionAssert.AreEqual(new[] { "Missing: Sales.Store, column Name", "1 of 2 linked columns are in the database." }, OutputLines());
    }

    [TestMethod]
    [DataRow("int", "boolean", true)]
    [DataRow("date", "dateTime", true)]
    [DataRow("varbinary(8)", "decimal", true)]
    [DataRow("decimal(10,2)", "boolean", true)]
    [DataRow("tinyint(1)", "boolean", false)]
    [DataRow("NUMBER(1,0)", "boolean", false)]
    [DataRow("TEXT", "date", false)]
    [DataRow("datetime2", "dateTime", false)]
    [DataRow("something", "integer", false)]
    public void Check_ColumnWhoseTypeDoesNotFitItsDatatype_IsNamed(string columnType, string datatype, bool isWrong)
    {
        _files.Add("shop/typed.ttl", Prefixes + $$"""ex:T rr:logicalTable [ rr:tableName "Truck" ] ; rr:subjectMap [ rr:template "p:/{Id}" ] ; rr:predicateObjectMap [ rr:predicate ex:typed ; rr:objectMap [ rr:column "Typed" ; rr:datatype <http://www.w3.org/2001/XMLSchema#{{datatype}}> ] ] .""");
        TableName store = new("Sales", "Store");
        TableName truck = new(null, "Truck");
        _database.Columns = [new DatabaseColumn(store, "ID", "int"), new DatabaseColumn(store, "Name", "text"), new DatabaseColumn(truck, "Id", "int"), new DatabaseColumn(truck, "Typed", columnType)];

        Assert.AreEqual(isWrong ? ScOWLExitCodes.Failure : ScOWLExitCodes.Success, Check("--connection", "x"), _error.ToString());

        Assert.AreEqual(isWrong, OutputLines().Contains($"Wrong type: Truck, column Typed is {columnType}, but the mapping calls it http://www.w3.org/2001/XMLSchema#{datatype}."));
    }

    [TestMethod]
    [DataRow("Truck", new[] { "2 of 2 linked columns are in the database." })]
    [DataRow("Van", new[] { "Missing: Truck", "2 of 2 linked columns are in the database." })]
    public void Check_TableOfWhichNoColumnIsLinked_MustBeThereToo(string existing, string[] expected)
    {
        _files.Add("shop/fixed.ttl", Prefixes + """ex:T rr:logicalTable [ rr:tableName "Truck" ] ; rr:subject ex:Fleet ; rr:predicateObjectMap [ rr:predicate ex:kind ; rr:object "road" ] .""");
        TableName store = new("Sales", "Store");
        _database.Columns = [new DatabaseColumn(store, "ID", "int"), new DatabaseColumn(store, "Name", "text"), new DatabaseColumn(new TableName(null, existing), "Id", "int")];

        Assert.AreEqual(expected.Length == 1 ? ScOWLExitCodes.Success : ScOWLExitCodes.Failure, Check("--connection", "x"));

        CollectionAssert.AreEqual(expected, OutputLines());
    }

    [TestMethod]
    [DataRow(null, new[] { "Not linked in SALES.store: Phone, Fax", "Table not linked: Sales.Truck (1 column)", "2 of 5 columns linked, in 1 of 2 tables." })]
    [DataRow("truck", new[] { "Table not linked: Sales.Truck (1 column)", "0 of 1 column linked, in 0 of 1 table." })]
    [DataRow("sales.STORE", new[] { "Not linked in SALES.store: Phone, Fax", "2 of 4 columns linked, in 1 of 1 table." })]
    public void Coverage_WhatIsLeftOut_IsListedAndIsNoFailure(string? table, string[] expected)
    {
        AddColumnsForCoverage();

        Assert.AreEqual(ScOWLExitCodes.Success, Coverage(table is null ? [] : [table]));

        CollectionAssert.AreEqual(expected, OutputLines());
    }

    [TestMethod]
    [DataRow(ScOWLExitCodes.Failure, "The database has no table or view called Van.", "Van")]
    [DataRow(ScOWLExitCodes.UsageError, "unexpected argument 'Van'", "Truck", "Van")]
    public void Coverage_Problem_IsExplained(int exitCode, string expected, params string[] arguments)
    {
        AddColumnsForCoverage();

        Assert.AreEqual(exitCode, Coverage(arguments));

        Assert.Contains(expected, _error.ToString());
    }

    [TestMethod]
    public void Describe_PropertyWithAFixedValue_ShowsTheValue()
    {
        _files.Add("fixed.ttl", Prefixes + """ex:T rr:logicalTable [ rr:tableName "Truck" ] ; rr:subject ex:Fleet ; rr:predicateObjectMap [ rr:predicate ex:kind ; rr:object "road" ] .""");

        Assert.AreEqual(ScOWLExitCodes.Success, Describe("kind", "--ontology", "fixed.ttl"), _error.ToString());

        Assert.Contains("In the database: Truck (always ", _output.ToString());
        Assert.Contains("road", _output.ToString());
    }

    [TestMethod]
    public void Check_UnexpectedArgument_IsAUsageError()
    {
        Assert.AreEqual(ScOWLExitCodes.UsageError, Check("extra"));
    }

    [TestMethod]
    public void DiskFileSource_NothingThere_IsExplained()
    {
        ScOWLException exception = Assert.ThrowsExactly<ScOWLException>(() => new DiskFileSource().List("no such folder", [".rq"]));

        Assert.AreEqual("There is no file or folder called no such folder.", exception.Message);
    }

    [TestMethod]
    public void DiskFileSource_Folder_ListsOnlyOntologyFiles()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("scowl");
        try
        {
            string inner = Path.Combine(folder.CreateSubdirectory("inner").FullName, "a.TTL");
            File.WriteAllText(inner, "text");
            File.WriteAllText(Path.Combine(folder.FullName, "notes.txt"), "text");
            DiskFileSource source = new();

            CollectionAssert.AreEqual(new[] { inner }, source.List(folder.FullName, [".ttl"]).ToArray());
            Assert.StartsWith("file:///", source.BaseIriOf(inner));
            using TextReader reader = source.Open(inner);
            Assert.AreEqual("text", reader.ReadToEnd());
            Assert.Contains("Cannot read", Assert.ThrowsExactly<Foundation.ScOWLException>(() => source.Open(inner + "x")).Message);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [TestMethod]
    [DataRow("ask")]
    [DataRow("check")]
    [DataRow("describe")]
    public void Run_StatementThatIsNotUsed_IsAWarningAndChangesNothingElse(string command)
    {
        int exitCode = RunCommand();
        string output = _output.ToString();
        Assert.IsEmpty(_error.ToString());
        _output.GetStringBuilder().Clear();
        _files.Add("shop/more.ttl", Prefixes + "ex:owner a owl:SymmetricProperty . ex:owns a owl:SymmetricProperty .");

        Assert.AreEqual(exitCode, RunCommand());
        Assert.AreEqual(output, _output.ToString());
        Assert.AreEqual(
            $"scowl {command}: warning: ScOWL does not use symmetric properties (owl:SymmetricProperty), so an answer can miss something. "
                + "The ontology files have 2. The first is about <http://example.com/owner>, in shop/more.ttl line 1." + Environment.NewLine,
            _error.ToString());

        int RunCommand() => command switch
        {
            "ask" => Ask("--connection", "x", "--query", Query),
            "check" => Check("--connection", "x"),
            _ => Describe("name", "--ontology", "shop"),
        };
    }

    [TestMethod]
    public void Explain_Question_ShowsTheSqlAndTheValuesAndRunsNothing()
    {
        _database.Values = ["O'Brien\nDROP\u2028x\u0085y", 7L, 1.5m, 0.5, true];

        Assert.AreEqual(ScOWLExitCodes.Success, Explain(Query), _error.ToString());

        string[] expected =
        [
            "SELECT 1",
            "-- The values for the places in it, in order:",
            "-- 1: \"O'Brien\\nDROP\\u2028x\\u0085y\"",
            "-- 2: 7",
            "-- 3: 1.5",
            "-- 4: 0.5",
            "-- 5: true",
        ];
        CollectionAssert.AreEqual(expected, OutputLines());
        Assert.IsEmpty(_error.ToString());
        Assert.IsFalse(_database.HasRun);
        Assert.IsTrue(_database.IsDisposed);
    }

    [TestMethod]
    public void Explain_MisspelledVariableInMinus_Warns()
    {
        Explain("SELECT ?s { ?s <http://example.com/name> ?name MINUS { ?z <http://example.com/name> \"x\" } FILTER(?name != \"y\") }");

        Assert.Contains("scowl explain: warning: MINUS shares no variable", _error.ToString());
    }

    [TestMethod]
    public void Explain_NothingCanMatch_SaysThatNoSqlIsSent()
    {
        Assert.AreEqual(ScOWLExitCodes.Success, Explain("SELECT ?name { <http://elsewhere.example/1> <http://example.com/name> ?name }"));

        Assert.StartsWith("-- ScOWL sends no SQL.", _output.ToString());
    }

    [TestMethod]
    [DataRow(Query, "name,s", "The names are s,name, and expected were name,s.")]
    [DataRow(Query, "s,name\nx:/2,B\nx:/1,\"A\"\"\n,\"", null)]
    [DataRow(Query + " ORDER BY ?name", "s,name\r\nx:/1,\"A\"\"\r\n,\"\r\nx:/2,B\r\n", null)]
    [DataRow(Query + " ORDER BY ?name", "s,name\nx:/2,B\nx:/1,\"A\"\"\n,\"", "The rows are right, but not their order. Row 1 is x:/1,\"A\"\"\\n,\", and expected was x:/2,B.")]
    [DataRow(Query, "s,name\nx:/2,B\nx:/2,B", "1 row missing: x:/2,B|1 row too many: x:/1,\"A\"\"\\n,\"")]
    [DataRow(Query, "s,name", "2 rows too many. The first: x:/1,\"A\"\"\\n,\"")]
    [DataRow(Query, "", "The file with the expected answer is empty. It needs at least the line with the names.")]
    [DataRow(Query, "s,\"name", "There is no expected answer in saved/a.csv: a quotation mark in it has no end.")]
    [DataRow(Query, null, "There is no expected answer in saved/a.csv: Cannot read saved/a.csv")]
    public void Test_Answer_IsComparedWithTheExpectedOne(string query, string? expectedAnswer, string? problems)
    {
        _database.Rows = [[1L, "A\"\n,"], [2L, "B"]];
        _files.Add("saved/a.rq", query);
        if (expectedAnswer is not null)
        {
            _files.Add("saved/a.csv", expectedAnswer);
        }

        int exitCode = Test();

        string[] expected = problems is null
            ? ["right  saved/a.rq", "1 of 1 questions have the expected answer."]
            : ["WRONG  saved/a.rq", .. problems.Split('|').Select(problem => "       " + problem), "0 of 1 questions have the expected answer."];
        CollectionAssert.AreEqual(expected, OutputLines());
        Assert.AreEqual(problems is null ? ScOWLExitCodes.Success : ScOWLExitCodes.Failure, exitCode);
    }

    [TestMethod]
    public void Test_QuestionThatIsNoSparql_IsWrongAndTheOthersAreStillAsked()
    {
        _database.Rows = [[1L, "A"]];
        _files.Add("saved/a.rq", "SELECT");
        _files.Add("saved/b.rq", Query);
        _files.Add("saved/b.csv", "s,name\nx:/1,A\n");

        Assert.AreEqual(ScOWLExitCodes.Failure, Test());

        Assert.AreEqual("WRONG  saved/a.rq", OutputLines()[0]);
        CollectionAssert.AreEqual(new[] { "right  saved/b.rq", "1 of 2 questions have the expected answer." }, OutputLines()[^2..]);
    }

    [TestMethod]
    public void Test_FolderWithoutQuestions_IsAFailure()
    {
        Assert.AreEqual(ScOWLExitCodes.Failure, Test());

        Assert.Contains("There are no questions (.rq) in saved.", _error.ToString());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Check_NameWithADot_IsAWholeNameOnlyWithoutSuchASchema(bool hasSchema)
    {
        TableName whole = new(null, "sales.store");
        _database.Columns = [new(whole, "ID", "int"), new(whole, "Name", "text")];
        if (hasSchema)
        {
            _database.Columns = [.. _database.Columns, new(new("Sales", "Store"), "ID", "int")];
        }

        Assert.AreEqual(hasSchema ? ScOWLExitCodes.Failure : ScOWLExitCodes.Success, Check("--connection", "x"), _error.ToString());

        string[] expected = hasSchema
            ? ["Missing: Sales.Store, column Name", "1 of 2 linked columns are in the database."]
            : ["2 of 2 linked columns are in the database."];
        CollectionAssert.AreEqual(expected, OutputLines());
    }

    [TestMethod]
    public void Coverage_NameWithADot_IsLinkedToTheTableOfThatWholeName()
    {
        TableName whole = new(null, "Sales.Store");
        _database.Columns = [new(whole, "ID", "int"), new(whole, "Name", "text"), new(whole, "Fax", "text")];

        Assert.AreEqual(ScOWLExitCodes.Success, Coverage(), _error.ToString());

        CollectionAssert.AreEqual(new[] { "Not linked in Sales.Store: Fax", "2 of 3 columns linked, in 1 of 1 table." }, OutputLines());
    }

    private void AddColumnsForCoverage()
    {
        TableName store = new("SALES", "store");
        _database.Columns = [new(new("Sales", "Truck"), "Id", "int"), new(store, "id", "int"), new(store, "Name", "text"), new(store, "Phone", "text"), new(store, "Fax", "text")];
    }

    private int Coverage(params string[] arguments) =>
        Run(new CoverageCommand([new TurtleReader()], _files, [_database], _ => null), ["--ontology", "shop", "--database", "fake", "--connection", "x", .. arguments]);

    private int Test() =>
        Run(new TestCommand([new TurtleReader()], _files, [_database], _ => null), "--ontology", "shop", "--database", "fake", "--connection", "x", "--questions", "saved");

    private int Explain(string query) =>
        Run(new ExplainCommand([new TurtleReader()], _files, [_database], _ => null), "--ontology", "shop", "--database", "fake", "--connection", "x", "--query", query);

    private void AddOwners() => _files.Add("owners.ttl", Prefixes + """
        ex:owns owl:inverseOf ex:owner ; rdfs:domain ex:Seller ; rdfs:range ex:Holding .
        ex:owner rdfs:domain ex:Owned ; rdfs:range ex:Person .
        ex:S rr:predicateObjectMap [ rr:predicate ex:owner ; rr:objectMap [ rr:template "p:/{OwnerID}" ] ] .
        """);

    private int Describe(params string[] arguments) => Run(new DescribeCommand([new TurtleReader()], _files), arguments);

    private int Ask(params string[] arguments) => Run(CreateAsk(), ["--ontology", "shop", "--database", "fake", .. arguments]);

    private int Check(params string[] arguments) =>
        Run(new CheckCommand([new TurtleReader()], _files, [_database], _ => _connectionVariable), ["--ontology", "shop", "--database", "fake", .. arguments]);

    private AskCommand CreateAsk() => new([new TurtleReader()], _files, [_database], _ => _connectionVariable);

    private int Run(IScOWLCommand command, params string[] arguments) =>
        command.Run(new ScOWLInvocation(arguments, TextReader.Null, _output, _error, CancellationToken.None));

    private string[] OutputLines() => _output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    private sealed class FakeFiles : IFileSource
    {
        private readonly SortedDictionary<string, string> _texts = new(StringComparer.Ordinal);

        public void Add(string path, string text) => _texts[path] = text;

        public IReadOnlyList<string> List(string path, IReadOnlyList<string> extensions) =>
            _texts.ContainsKey(path) ? [path] : [.. _texts.Keys.Where(file => file.StartsWith(path + "/", StringComparison.Ordinal) && extensions.Contains(Path.GetExtension(file)))];

        public TextReader Open(string path) => _texts.TryGetValue(path, out string? text) ? new StringReader(text) : throw new ScOWLException($"Cannot read {path}");

        public string BaseIriOf(string path) => "http://base.example/" + path;
    }

    private sealed class FakeDatabase : IDatabaseProvider, IDatabaseSession
    {
        public string Name => "fake";

        public string Description => "For tests";

        public DatabaseCapabilities Capabilities => DatabaseCapabilities.Read;

        public string? Connection { get; private set; }

        public bool IsDisposed { get; private set; }

        public bool HasRun { get; private set; }

        public object[] Values { get; set; } = [];

        public object?[][] Rows { get; set; } = [];

        public string? Refusal { get; set; }

        public IReadOnlyList<DatabaseColumn> Columns { get; set; } = [];

        public IDatabaseSession Open(string connectionInformation)
        {
            Connection = connectionInformation;
            return this;
        }

        public IReadOnlyList<DatabaseColumn> ReadColumns() => Columns;

        public bool HoldsTexts(TableName table, string column) => false;

        public DatabaseKeys ReadKeys() => new([], []);

        public DatabaseStatement Explain(RelationalQuery query) => new("SELECT 1", Values);

        public IEnumerable<IReadOnlyList<object?>> Run(RelationalQuery query, CancellationToken cancellationToken)
        {
            HasRun = true;
            if (IsSlow)
            {
                return Wait(cancellationToken);
            }

            return Refusal is null ? Rows : Refuse();
        }

        public bool IsSlow { get; set; }

        private static IEnumerable<object?[]> Wait(CancellationToken cancellationToken)
        {
            cancellationToken.WaitHandle.WaitOne(TimeSpan.FromSeconds(30));
            cancellationToken.ThrowIfCancellationRequested();
            yield break;
        }

        // A database refuses when the first row is asked for, not when the query is handed over.
        private IEnumerable<object?[]> Refuse()
        {
            foreach (object?[] row in Rows)
            {
                yield return row;
            }

            throw new DatabaseException(Refusal!);
        }

        public void Dispose() => IsDisposed = true;
    }
}
