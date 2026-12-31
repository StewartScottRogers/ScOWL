namespace ScOWL.Nest.UnitTests;

[TestClass]
public sealed class RowFilesTests
{
    [TestMethod]
    public void EveryValueComesBackAsItWasAndMissingIsNotEmpty()
    {
        string?[][] rows =
        [
            ["a", null, string.Empty],
            ["comma, \"quote\"", "two\nlines", "kept\r"],
            [null, " spaced ", "Zoë 李"],
            [null],
        ];
        using StringWriter written = new();
        foreach (string?[] row in rows)
        {
            RowFiles.Write(written, row);
        }

        using StringReader csv = new(written.ToString());
        IReadOnlyList<string?>[] read = [.. RowFiles.Read(csv)];

        Assert.HasCount(rows.Length, read);
        for (int number = 0; number < rows.Length; number++)
        {
            CollectionAssert.AreEqual(rows[number], read[number].ToArray());
        }
    }

    [TestMethod]
    [DataRow("a,b")]
    [DataRow("\"a\n")]
    public void ACutOffFileIsRefused(string text)
    {
        using StringReader csv = new(text);

        Assert.ThrowsExactly<NestException>(() => RowFiles.Read(csv).ToList());
    }
}
