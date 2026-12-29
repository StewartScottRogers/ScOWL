using ScOWL.Databases.Abstractions;
using ScOWL.Ontology;

namespace ScOWL.Mapping;

[TestClass]
public sealed class R2rmlReaderTests
{
    private const string Store = "ex:S rr:logicalTable [ rr:tableName \"Sales.\\\"My Store\\\"\" ] ; rr:subjectMap [ rr:template \"x:/store/{ID}\" ; rr:class ex:Store ] . ";

    [TestMethod]
    public void Read_MapSplitOverFiles_IsOneMap()
    {
        DatabaseMapping mapping = Read(
            Store,
            "ex:S rr:predicateObjectMap [ rr:predicate ex:name ; rr:objectMap [ rr:column \"Name\" ; rr:language \"EN\" ] ] .");

        TableMap map = mapping.Tables.Single();
        Assert.AreEqual(new TableName("Sales", "My Store"), map.Table);
        CollectionAssert.AreEqual(new[] { "http://example.com/Store" }, map.Classes.ToArray());
        Assert.AreEqual(new PropertyMap("http://example.com/name", new ColumnValue("Name", null, "en")), map.Properties.Single());
    }

    [TestMethod]
    public void UsedColumns_ListsColumnsOnBothSidesOfALink()
    {
        DatabaseMapping mapping = Read(
            Store,
            "ex:O rr:logicalTable [ rr:tableName \"Orders\" ] ; rr:subjectMap [ rr:template \"x:/order/{OID}\" ] ; "
            + "rr:predicateObjectMap [ rr:predicate ex:at ; rr:objectMap [ rr:parentTriplesMap ex:S ; rr:joinCondition [ rr:child \"SID\" ; rr:parent \"Code\" ] ] ] ; "
            + "rr:predicateObjectMap [ rr:predicate ex:by ; rr:objectMap [ rr:template \"x:/person/{PID}\" ] ] .");

        CollectionAssert.AreEquivalent(
            new[] { "Orders.OID", "Orders.SID", "Sales.My Store.Code", "Orders.PID", "Sales.My Store.ID" },
            mapping.UsedColumns().Select(used => $"{used.Table}.{used.Column}").ToArray());
    }

    [TestMethod]
    public void Read_NoLinks_IsEmpty()
    {
        Assert.IsEmpty(Read("ex:Store a owl:Class .").Tables);
    }

    [TestMethod]
    public void Read_PropertyLinkedToTwoColumns_NamesBothFiles()
    {
        OntologyConflictException exception = Assert.ThrowsExactly<OntologyConflictException>(() => Read(
            Store,
            "ex:S rr:predicateObjectMap [ rr:predicate ex:name ; rr:objectMap [ rr:column \"Name\" ] ] .",
            "ex:S rr:predicateObjectMap [ rr:predicate ex:name ; rr:objectMap [ rr:column \"Title\" ] ] ."));

        Assert.Contains("2.ttl line 1", exception.Message);
        Assert.Contains("3.ttl line 1", exception.Message);
        Assert.Contains("the column Name and the column Title", exception.Message);
    }

    [TestMethod]
    public void Read_TwoTablesForOneMap_NamesBothFiles()
    {
        OntologyConflictException exception = Assert.ThrowsExactly<OntologyConflictException>(
            () => Read(Store, "ex:S rr:logicalTable [ rr:tableName \"Other\" ] ."));

        Assert.Contains("1.ttl line 1", exception.Message);
        Assert.Contains("2.ttl line 1", exception.Message);
    }

    [TestMethod]
    [DataRow("ex:S rr:predicateObjectMap [ rr:predicate ex:a ] .", "needs an rr:predicate and an rr:objectMap")]
    [DataRow("ex:S rr:predicateObjectMap [ rr:predicate ex:a ; rr:objectMap [ rr:language \"en\" ] ] .", "needs exactly one of")]
    [DataRow("ex:S rr:predicateObjectMap [ rr:predicate ex:a ; rr:objectMap [ rr:constant 5 ] ] .", "does not support rr:constant")]
    [DataRow("ex:S rr:predicateObjectMap [ rr:predicate \"a\" ; rr:objectMap [ rr:column \"A\" ] ] .", "needs an IRI")]
    [DataRow("ex:S rr:predicateObjectMap [ rr:predicate ex:a ; rr:objectMap [ rr:column ex:A ] ] .", "needs a text in quotes")]
    [DataRow("ex:S rr:predicateObjectMap [ rr:predicate ex:a ; rr:objectMap [ rr:template \"x:/a\" ] ] .", "needs a column in braces")]
    [DataRow("ex:S rr:predicateObjectMap [ rr:predicate ex:a ; rr:objectMap [ rr:parentTriplesMap ex:Lost ] ] .", "Lost>, which no file describes")]
    [DataRow("ex:T rr:logicalTable [ rr:tableName \"T\" ] .", "rr:subjectMap is missing")]
    [DataRow("ex:T rr:logicalTable [ rr:sqlQuery \"DELETE T\" ] .", "does not accept rr:sqlQuery")]
    [DataRow("ex:T rr:logicalTable [ rr:tableName \"T\" ; rr:sqlQuery \"SELECT 1\" ] .", "Create a view")]
    [DataRow("ex:T rr:logicalTable [ rr:tableName \"a.b.c\" ] .", "more parts than a schema and a name")]
    public void Read_UnusableLink_SaysWhy(string text, string expected)
    {
        MappingException exception = Assert.ThrowsExactly<MappingException>(() => Read(Store, text));

        Assert.Contains(expected, exception.Message);
    }

    private static DatabaseMapping Read(params string[] files) => R2rmlReader.Read(OntologyText.Merge(files));
}
