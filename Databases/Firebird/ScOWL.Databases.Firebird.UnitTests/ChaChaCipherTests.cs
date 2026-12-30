using System.Text;

namespace ScOWL.Databases.Firebird;

[TestClass]
public sealed class ChaChaCipherTests
{
    private static readonly byte[] Key = [.. Enumerable.Range(0, 32).Select(number => (byte)number)];

    // The example in section 2.4.2 of RFC 8439, which starts to count at 1.
    [TestMethod]
    public void Apply_ExampleOfTheStandard_GivesItsAnswer()
    {
        byte[] text = Encoding.ASCII.GetBytes("Ladies and Gentlemen of the class of '99: If I could offer you only one tip for the future, sunscreen would be it.");
        ChaChaCipher cipher = new(Key, Convert.FromHexString("000000000000004A0000000000000001"));

        cipher.Apply(text.AsSpan(0, 5));
        cipher.Apply(text.AsSpan(5));

        Assert.AreEqual("6E2E359A2568F98041BA0728DD0D6981E97E7AEC1D4360C20A27AFCCFD9FAE0BF91B65C5524733AB8F593DABCD62B3571639D624E65152AB8F530C359F0861D807CA0DBF500D6A6156A38E088A22B65E52BC514D16CCF806818CE91AB77937365AF90BBF74A35BE6B40B8EEDF2785E42874D", Convert.ToHexString(text));
    }

    [TestMethod]
    [DataRow("000000000000004A")]
    [DataRow("000000000000004A00000000FFFFFFFE")]
    public void Apply_Twice_GivesTheTextBack(string nonce)
    {
        byte[] text = new byte[100];

        new ChaChaCipher(Key, Convert.FromHexString(nonce)).Apply(text);
        Assert.IsTrue(text.Any(letter => letter != 0));
        new ChaChaCipher(Key, Convert.FromHexString(nonce)).Apply(text);

        Assert.IsTrue(text.All(letter => letter == 0));
    }

    [TestMethod]
    public void Apply_CounterIsFull_StopsInsteadOfRepeatingItself()
    {
        ChaChaCipher cipher = new(Key, Convert.FromHexString("000000000000004A00000000FFFFFFFF"));

        Assert.ThrowsExactly<InvalidOperationException>(() => cipher.Apply(new byte[65]));
    }
}
