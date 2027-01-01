namespace ScOWL.Databases.Abstractions;

/// <summary>
/// Stops a question while its own thread waits for the database. It starts a thread only once somebody cancels.
/// </summary>
internal sealed class Interruption : IDisposable
{
    private readonly Lock _gate = new();
    private readonly ManualResetEventSlim _over = new();
    private readonly Action _interrupt;
    private readonly TimeSpan _pause;
    private readonly CancellationTokenRegistration _registration;
    private bool _isOver;

    /// <summary>Starts to watch for a cancellation.</summary>
    /// <param name="interrupt">Tells the database to stop. It must not throw.</param>
    /// <param name="pause">How long to wait before telling it again, because it may have come just before the question did.</param>
    /// <param name="cancellationToken">Says when to stop.</param>
    internal Interruption(Action interrupt, TimeSpan pause, CancellationToken cancellationToken)
    {
        _interrupt = interrupt;
        _pause = pause;
        _registration = cancellationToken.Register(Start);
    }

    /// <summary>Gets whether the database was told to stop.</summary>
    internal bool WasUsed { get; private set; }

    /// <summary>Hands over rows, and says that the question was cancelled when that is why they end.</summary>
    internal static IEnumerable<T> Watch<T>(IEnumerable<T> rows, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IEnumerator<T> row = rows.GetEnumerator();
        while (MoveNext(row, cancellationToken))
        {
            yield return row.Current;
        }
    }

    /// <summary>Ends the watch. The database is not told to stop after this, so its next question is safe.</summary>
    public void Dispose()
    {
        _registration.Dispose();
        _over.Set();
        lock (_gate)
        {
            _isOver = true;
        }
    }

    private static bool MoveNext<T>(IEnumerator<T> row, CancellationToken cancellationToken)
    {
        bool hasRow;
        try
        {
            hasRow = row.MoveNext();
        }
        catch (DatabaseException exception) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("The question was cancelled.", exception, cancellationToken);
        }

        // A database that was told to stop can also just give no more rows.
        cancellationToken.ThrowIfCancellationRequested();
        return hasRow;
    }

    // Whoever cancels must not have to wait for the database.
    private void Start() => new Thread(InterruptUntilOver) { IsBackground = true, Name = "ScOWL stops a question" }.Start();

    private void InterruptUntilOver()
    {
        do
        {
            lock (_gate)
            {
                if (_isOver)
                {
                    return;
                }

                WasUsed = true;
                _interrupt();
            }
        }
        while (!_over.Wait(_pause));
    }
}
