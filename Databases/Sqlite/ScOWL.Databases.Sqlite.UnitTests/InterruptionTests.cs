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

    [TestMethod]
    [Timeout(60_000)]
    public void Query_WithoutATokenOfItsOwn_StopsWithTheSession()
    {
        using CancellationTokenSource session = new();
        using SqliteConnection connection = SqliteConnection.Open(":memory:", isReadOnly: false, session.Token);
        IEnumerable<object?[]> endless = connection.Query("WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n) SELECT count(*) FROM n", [], CancellationToken.None);
        Thread canceller = new(() =>
        {
            Thread.Sleep(TimeSpan.FromMilliseconds(200));
            session.Cancel();
        });
        canceller.Start();

        _ = Assert.ThrowsExactly<OperationCanceledException>(() => endless.ToArray());

        canceller.Join();
    }

    [TestMethod]
    [Timeout(60_000)]
    public void Abandonment_CancelledWhileTheWorkGoesOn_StopsWaitingAndDisposesWhatComesLate()
    {
        using CancellationTokenSource cancellation = new();
        using ManualResetEventSlim release = new();
        using Made made = new();
        Made Work()
        {
            cancellation.Cancel();
            release.Wait();
            return made;
        }

        _ = Assert.ThrowsExactly<OperationCanceledException>(() => Abandonment.Wait(Work, cancellation.Token));
        Assert.IsFalse(made.IsDisposed.IsSet);

        release.Set();
        made.IsDisposed.Wait();
    }

    [TestMethod]
    public void Abandonment_NobodyCancels_GivesTheResultOrTheFailure()
    {
        using CancellationTokenSource cancellation = new();
        using Made made = new();

        Assert.AreSame(made, Abandonment.Wait(() => made, cancellation.Token));
        _ = Assert.ThrowsExactly<DatabaseException>(() => Abandonment.Wait<Made>(() => throw new DatabaseException("No."), cancellation.Token));
        Assert.IsFalse(made.IsDisposed.IsSet);
    }

    private sealed class Made : IDisposable
    {
        internal ManualResetEventSlim IsDisposed { get; } = new();

        public void Dispose() => IsDisposed.Set();
    }

    private void Count() => Interlocked.Increment(ref _count);
}
