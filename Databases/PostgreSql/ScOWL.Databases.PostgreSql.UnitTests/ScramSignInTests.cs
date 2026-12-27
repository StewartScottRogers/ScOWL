using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.PostgreSql;

/// <summary>The example of RFC 7677, section 3.</summary>
[TestClass]
public sealed class ScramSignInTests
{
    private const string Challenge = "r=rOprNGfwEbeRWgbNEkqO%hvYDpWUa2RaTCAfuxFIlj)hNlF$k0,s=W22ZaJ0SNY7soEsUEjb6gQ==,i=4096";

    private readonly ScramSignIn _signIn = new("pencil", "user", "rOprNGfwEbeRWgbNEkqO");

    [TestMethod]
    public void Answer_ExampleOfTheStandard_IsTheExpectedProof()
    {
        Assert.AreEqual("n,,n=user,r=rOprNGfwEbeRWgbNEkqO", _signIn.FirstMessage);
        Assert.AreEqual("c=biws,r=rOprNGfwEbeRWgbNEkqO%hvYDpWUa2RaTCAfuxFIlj)hNlF$k0,p=dHzbZapWIk4jUhN+Ute9ytag9zjfMHgsqmmiz7AndVQ=", _signIn.Answer(Challenge));

        _signIn.CheckServer("v=6rriTRBi23WpRR/wtup+mMhUZUn/dB5nLTJRsjl95G4=");

        Assert.IsTrue(_signIn.IsServerProved);
    }

    [TestMethod]
    public void CheckServer_WrongProof_IsRefused()
    {
        _signIn.Answer(Challenge);

        Assert.ThrowsExactly<DatabaseException>(() => _signIn.CheckServer("v=AAAATRBi23WpRR/wtup+mMhUZUn/dB5nLTJRsjl95G4="));
        Assert.IsFalse(_signIn.IsServerProved);
    }

    [TestMethod]
    [DataRow("r=somebodyElse,s=W22ZaJ0SNY7soEsUEjb6gQ==,i=4096")]
    [DataRow("r=rOprNGfwEbeRWgbNEkqO,s=W22ZaJ0SNY7soEsUEjb6gQ==,i=4096")]
    [DataRow("r=rOprNGfwEbeRWgbNEkqOx,s=W22ZaJ0SNY7soEsUEjb6gQ==,i=2000000000")]
    [DataRow("r=rOprNGfwEbeRWgbNEkqOx,s=***,i=4096")]
    [DataRow("nonsense")]
    public void Answer_ChallengeThatMakesNoSense_IsRefused(string challenge)
    {
        Assert.ThrowsExactly<DatabaseException>(() => _signIn.Answer(challenge));
    }
}
