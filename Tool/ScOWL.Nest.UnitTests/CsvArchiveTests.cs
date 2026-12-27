using System.Text.Json;

namespace ScOWL.Nest.UnitTests;

[TestClass]
public sealed class CsvArchiveTests
{
    [TestMethod]
    public void QuotedFieldsAreReadAndEmptyOnesAreMissing()
    {
        DatasetTable table = new("t", 0, [new("Name", "text(20)", true), new("Id", "int")]);
        using StringReader csv = new("Id,Skipped,Name\r\n1,x,\"a, \"\"b\"\"\nc\"\r\n2,,\r\n");

        string read = string.Join(';', CsvArchive.ReadTable(csv, table)
            .Select(row => string.Join('|', row.Select(value => value.ValueKind == JsonValueKind.Undefined ? "-" : value.ToString()))));

        Assert.AreEqual("a, \"b\"\nc|1;-|2", read);
    }
}
