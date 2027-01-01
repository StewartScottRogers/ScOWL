using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ScOWL.Console;

/// <summary>Presses Ctrl+C on a <c>scowl</c> that runs as its own process.</summary>
[TestClass]
public sealed class InterruptTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("scowl-");

    public void Dispose() => _folder.Delete(recursive: true);

    // Windows can send only Ctrl+Break to one process. ScOWL gets both in the same way.
    [TestMethod]
    [Timeout(120_000)]
    public async Task Ask_CtrlC_StopsTheQuestion()
    {
        // The warning about this ontology says that the files are read, and the question is next.
        string ontology = Path.Combine(_folder.FullName, "a.ttl");
        File.WriteAllText(ontology, """
            @prefix owl: <http://www.w3.org/2002/07/owl#> .
            @prefix rr: <http://www.w3.org/ns/r2rml#> .
            @prefix ex: <http://example.com/> .
            ex:p a owl:ObjectProperty , owl:SymmetricProperty .
            @prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .
            @prefix xsd: <http://www.w3.org/2001/XMLSchema#> .
            ex:v a owl:DatatypeProperty ; rdfs:range xsd:integer .
            ex:Numbers a rr:TriplesMap ;
                rr:logicalTable [ rr:tableName "n" ] ;
                rr:subjectMap [ rr:template "http://example.com/n/{Id}" ] ;
                rr:predicateObjectMap [ rr:predicate ex:v ; rr:objectMap [ rr:column "Id" ] ] .
            """);
        string database = Path.Combine(_folder.FullName, "numbers.db");
        CreateDatabase(database, "CREATE TABLE n (Id INTEGER PRIMARY KEY); WITH RECURSIVE s(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM s WHERE i < 3000) INSERT INTO n SELECT i FROM s");

        // It counts 27 thousand million rows, which takes far longer than this test waits.
        const string Question = "PREFIX ex: <http://example.com/> SELECT (COUNT(*) AS ?c) { ?a ex:v ?x . ?b ex:v ?y . ?d ex:v ?z FILTER(?x + ?y + ?z < 0) }";

        ProcessStartInfo start = new("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in new[] { Path.Combine(AppContext.BaseDirectory, "scowl.dll"), "ask", "--ontology", ontology, "--database", "sqlite", "--connection", database, "--query", Question })
        {
            start.ArgumentList.Add(argument);
        }

        if (OperatingSystem.IsWindows())
        {
            start.CreateNewProcessGroup = true;
        }

        using Process scowl = Process.Start(start)!;
        try
        {
            string? warning = await scowl.StandardError.ReadLineAsync();
            Assert.Contains("warning", warning!);
            if (scowl.WaitForExit(TimeSpan.FromSeconds(2)))
            {
                Assert.Fail("The question ended by itself: " + await scowl.StandardError.ReadToEndAsync());
            }

            Press(scowl);

            Assert.IsTrue(scowl.WaitForExit(TimeSpan.FromSeconds(30)), "scowl went on.");
            Assert.Contains("scowl: stopped.", await scowl.StandardError.ReadToEndAsync());
            Assert.AreEqual(OperatingSystem.IsWindows() ? unchecked((int)0xC000013A) : 130, scowl.ExitCode);
        }
        finally
        {
            if (!scowl.HasExited)
            {
                scowl.Kill();
                scowl.WaitForExit();
            }
        }
    }

    // ScOWL itself only reads, so the test makes its database with the same library, which ScOWL does not open to others.
    private static void CreateDatabase(string path, string statements)
    {
        string library = OperatingSystem.IsWindows() ? "winsqlite3.dll"
            : OperatingSystem.IsMacOS() ? "/usr/lib/libsqlite3.dylib"
            : "libsqlite3.so.0";
        nint sqlite = NativeLibrary.Load(library);
        TFunction Find<TFunction>(string name) => Marshal.GetDelegateForFunctionPointer<TFunction>(NativeLibrary.GetExport(sqlite, name));

        Assert.AreEqual(0, Find<Open>("sqlite3_open")(Encoding.UTF8.GetBytes(path + '\0'), out nint database));
        Assert.AreEqual(0, Find<Execute>("sqlite3_exec")(database, Encoding.UTF8.GetBytes(statements + '\0'), 0, 0, 0));
        Assert.AreEqual(0, Find<Close>("sqlite3_close")(database));
    }

    private static void Press(Process process)
    {
        const int CtrlBreak = 1;
        const int Interrupt = 2;
        bool isSent = OperatingSystem.IsWindows()
            ? GenerateConsoleCtrlEvent(CtrlBreak, process.Id)
            : Kill(process.Id, Interrupt) == 0;
        Assert.IsTrue(isSent, $"The signal could not be sent: error {Marshal.GetLastPInvokeError()}.");
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Open(byte[] path, out nint database);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Execute(nint database, byte[] statements, nint callback, nint argument, nint message);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Close(nint database);

    [DllImport("kernel32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GenerateConsoleCtrlEvent(int signal, int processGroup);

    [DllImport("libc", EntryPoint = "kill", SetLastError = true)]
    private static extern int Kill(int process, int signal);
}
