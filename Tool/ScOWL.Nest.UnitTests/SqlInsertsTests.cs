using System.Text.Json;

namespace ScOWL.Nest.UnitTests;

[TestClass]
public sealed class SqlInsertsTests
{
    private static readonly DatasetTable[] Tables =
    [
        new("Order Details", 0, [new("Id", "int"), new("Note", "text(20)", true), new("Price", "decimal(10,2)"), new("Day", "date", true), new("Gone", "bool")]),
    ];

    [TestMethod]
    public void RowsAreReadInTheOrderOfTheTableAndTyped()
    {
        const string script = """
            -- INSERT "Order Details" VALUES(0)
            /* don't read this */
            INSERT INTO "dbo"."Order Details"("Price","Id","Extra","Note","Day","Gone")
            VALUES('9.50', 1, 0x1C2F, N'it''s -- "so"', '7/4/1996', '1')
            Insert into [Order Details] values (-2, NULL, 3, NULL, 0), (3, '', 4, '2006-02-15 05:02:19.000', 1)
            INSERT Other VALUES(1)
            """;

        // A missing value is no JSON at all, as SqlDialect takes it.
        string read = string.Join(';', SqlInserts.Read(script, Tables)["Order Details"]
            .Select(row => string.Join('|', row.Select(value => value.ValueKind == JsonValueKind.Undefined ? "-" : value.ToString()))));

        Assert.AreEqual("""1|it's -- "so"|9.50|1996-07-04|True;-2|-|3|-|False;3||4|2006-02-15|True""", read);
    }

    [TestMethod]
    public void AColumnThatTheScriptDoesNotNameIsRefused()
    {
        NestException error = Assert.ThrowsExactly<NestException>(() => SqlInserts.Read("INSERT [Order Details] (Id, Noet, Price, Day, Gone) VALUES (1, 'x', 2, NULL, 0)", Tables));

        Assert.Contains("no column Note", error.Message);
    }

    [TestMethod]
    [DataRow("INSERT [Order Details] VALUES (1, 'x, 2, NULL, 0)")]
    [DataRow("INSERT [Order Details] VALUES (1, 'x', 2")]
    [DataRow("INSERT [Order Details] SELECT 1")]
    public void ACutOffScriptIsRefused(string script) => Assert.ThrowsExactly<NestException>(() => SqlInserts.Read(script, Tables));

    [TestMethod]
    public void ARowOfTheWrongLengthIsRefused()
    {
        NestException error = Assert.ThrowsExactly<NestException>(() => SqlInserts.Read("INSERT [Order Details] VALUES (1, 2)", Tables));

        Assert.Contains("2 values", error.Message);
    }
}
