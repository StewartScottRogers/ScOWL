using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Firebird;

[TestClass]
public sealed class SrpSignInTests
{
    [TestMethod]
    [DataRow("")]
    [DataRow("FF00")]
    [DataRow("0100AA0100")]
    [DataRow("0100AA020030")]
    [DataRow("0100AA0100300000")]
    [DataRow("0100AA01005A")]
    public void Answer_ChallengeThatMakesNoSense_IsRefused(string challenge)
    {
        SrpSignIn signIn = SrpSignIn.Create("ME", "secret");

        Assert.ThrowsExactly<DatabaseException>(() => signIn.Answer("Srp256", Convert.FromHexString(challenge)));
    }

    [TestMethod]
    public void Answer_KindThatScOwlDoesNotHave_IsRefused()
    {
        SrpSignIn signIn = SrpSignIn.Create("ME", "secret");

        Assert.Contains("Srp", Assert.ThrowsExactly<DatabaseException>(() => signIn.Answer("Legacy_Auth", Convert.FromHexString("0100AA010035"))).Message);
    }
}
