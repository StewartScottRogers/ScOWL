using ScOWL.Databases.Abstractions;

namespace ScOWL.Mapping;

[TestClass]
public sealed class OntologyDraftTests
{
    private static readonly TableName Store = new("Sales", "Store");
    private static readonly TableName Loose = new("Sales", "Loose");

    [TestMethod]
    public void Write_TwoTablesWithOneName_PutsTheSchemaInTheNamesOfTheirClasses()
    {
        TableName other = new("Old", "Store");

        string draft = Write([new(Store, "Id", "int"), new(other, "Id", "int")], new([new(Store, ["Id"]), new(other, ["Id"])], []));

        Assert.Contains("db:Sales_Store a owl:Class", draft);
        Assert.Contains("db:Old_Store a owl:Class", draft);
    }

    [TestMethod]
    public void Write_NamesThatBecomeTheSame_AreNumbered()
    {
        string draft = Write([new(Store, "a b", "int"), new(Store, "a_b", "int"), new(Store, "a-b", "int")], new([new(Store, ["a b"])], []));

        Assert.Contains("db:Store.a_b a ", draft);
        Assert.Contains("db:Store.a_b_2 a ", draft);
        Assert.Contains("db:Store.a_b_3 a ", draft);
    }

    [TestMethod]
    public void Create_TableWithoutAPrimaryKey_IsLeftOutWithTheLinksToIt()
    {
        OntologyDraft draft = OntologyDraft.Create(
            [new(Store, "Id", "int"), new(Loose, "Id", "int")],
            new([new(Store, ["Id"])], [new(Store, ["Id"], Loose, ["Id"])]),
            "x:/");

        Assert.HasCount(2, draft.Omissions);
        Assert.Contains("Sales.Loose has no primary key", draft.Omissions[0]);
        Assert.Contains("the link from Sales.Store (Id) to Sales.Loose is left out", draft.Omissions[1]);
        Assert.IsFalse(draft.IsEmpty);
    }

    [TestMethod]
    [DataRow("int", "integer")]
    [DataRow("bigint unsigned", "integer")]
    [DataRow("NUMBER(10)", "integer")]
    [DataRow("NUMBER(10,0)", "integer")]
    [DataRow("NUMBER(9,2)", "decimal")]
    [DataRow("NUMBER", "decimal")]
    [DataRow("numeric(9,2)", "decimal")]
    [DataRow("double precision", "double")]
    [DataRow("BINARY_DOUBLE", "double")]
    [DataRow("boolean", "boolean")]
    [DataRow("character varying(40)", "string")]
    [DataRow("tinyint(1)", null)]
    [DataRow("integer[]", null)]
    [DataRow("timestamp", null)]
    [DataRow("", null)]
    public void Write_TypeOfAColumn_IsTheRangeWhenItIsCertain(string dataType, string? expected)
    {
        string draft = Write([new(Store, "Id", dataType)], new([new(Store, ["Id"])], []));

        if (expected is null)
        {
            Assert.DoesNotContain("rdfs:range", draft);
        }
        else
        {
            Assert.Contains($"rdfs:range xsd:{expected} .", draft);
        }
    }

    [TestMethod]
    [DataRow("http://example.com/", true)]
    [DataRow("http://example.com/shop#", true)]
    [DataRow("http://example.com", false)]
    [DataRow("shop/", false)]
    [DataRow("/shop/", false)]
    [DataRow("http://example.com/{a}/", false)]
    [DataRow("http://example.com/> . <x:/", false)]
    [DataRow("", false)]
    public void CanStartWith_OnlyAnAbsoluteIriThatNamesCanFollow(string start, bool expected) =>
        Assert.AreEqual(expected, OntologyDraft.CanStartWith(start));

    private static string Write(IReadOnlyList<DatabaseColumn> columns, DatabaseKeys keys)
    {
        using StringWriter output = new();
        OntologyDraft.Create(columns, keys, "x:/").Write(output);
        return output.ToString();
    }
}
