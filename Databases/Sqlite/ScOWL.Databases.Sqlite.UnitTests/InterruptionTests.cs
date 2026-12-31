using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sqlite;

[TestClass]
public sealed class InterruptionTests
{
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(1);

    private int _count;

    [TestMethod]
    public void Dispose_NobodyCancelled_NeverInterrupts()
    {
        using CancellationTokenSource cancellation = new();
        Interruption interruption = new(Count, Pause, cancellation.Token);

        interruption.Dispose();
        cancellation.Cancel();

        Assert.IsFalse(interruption.WasUsed);
        Assert.AreEqual(0, _count);
    }

    [TestMethod]
    public void Cancel_InterruptThatCameTooEarly_IsRepeatedUntilTheEnd()
    {
        using CancellationTokenSource cancellation = new();
        Interruption interruption = new(Count, Pause, cancellation.Token);

        cancellation.Cancel();
        Assert.IsTrue(SpinWait.SpinUntil(() => Volatile.Read(ref _count) >= 3, TimeSpan.FromSeconds(30)));
        interruption.Dispose();
        int atTheEnd = Volatile.Read(ref _count);
        Thread.Sleep(50);

        Assert.IsTrue(interruption.WasUsed);
        Assert.AreEqual(atTheEnd, Volatile.Read(ref _count));
    }

    [TestMethod]
    public void Watch_RowsThatEndBecauseOfTheCancellation_AreNoWholeAnswer()
    {
        using CancellationTokenSource cancellation = new();

        Assert.ThrowsExactly<OperationCanceledException>(() => Interruption.Watch(CancelAndEnd(cancellation), cancellation.Token).ToArray());
    }

    [TestMethod]
    public void Watch_FailureWithoutACancellation_StaysAFailure() =>
        Assert.ThrowsExactly<DatabaseException>(() => Interruption.Watch(Fail(), CancellationToken.None).ToArray());

    private static IEnumerable<int> CancelAndEnd(CancellationTokenSource cancellation)
    {
        yield return 1;
        cancellation.Cancel();
    }

    private static IEnumerable<int> Fail()
    {
        yield return 1;
        throw new DatabaseException("It failed.");
    }

    private void Count() => Interlocked.Increment(ref _count);
}
