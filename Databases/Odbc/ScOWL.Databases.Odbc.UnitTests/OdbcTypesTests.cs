namespace ScOWL.Databases.Odbc;

[TestClass]
public sealed class OdbcTypesTests
{
    [TestMethod]
    public void Convert_TextFromTheDriver_BecomesTheRightType()
    {
        Assert.AreEqual(-5L, OdbcTypes.Convert("-5", 4));
        Assert.AreEqual(0.5m, OdbcTypes.Convert(".5", OdbcTypes.Decimal));
        Assert.IsTrue((bool)OdbcTypes.Convert("1", OdbcTypes.Bit));
        Assert.AreEqual(new DateOnly(2025, 1, 2), OdbcTypes.Convert("2025-01-02", 91));
        Assert.AreEqual(new DateTime(2025, 1, 2, 3, 4, 5), OdbcTypes.Convert("2025-01-02 03:04:05.000", 93));
        Assert.AreEqual("abc", OdbcTypes.Convert("abc", OdbcTypes.UnicodeText));
    }

    [TestMethod]
    public void Convert_NumberTooLargeForDotNet_StaysAText()
    {
        string digits = new('9', 38);

        Assert.AreEqual(digits, OdbcTypes.Convert(digits, OdbcTypes.Decimal));
    }
}
