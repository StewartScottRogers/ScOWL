namespace ScOWL.Databases.Abstractions;

/// <summary>Waits for a call that cannot be stopped, such as a driver's connect, only until somebody cancels.</summary>
internal static class Abandonment
{
    /// <summary>
    /// Runs the work and gives its result. When it is cancelled first, this stops waiting. The work goes on by itself,
    /// and what it still makes is disposed.
    /// </summary>
    internal static T Wait<T>(Func<T> work, CancellationToken cancellationToken)
        where T : IDisposable
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!cancellationToken.CanBeCanceled)
        {
            return work();
        }

        // A thread of its own, because it can wait for a long time.
        Task<T> task = Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        try
        {
            _ = Task.WaitAny([task], cancellationToken);
        }
        catch (OperationCanceledException)
        {
            _ = task.ContinueWith(
                done =>
                {
                    if (done.IsCompletedSuccessfully)
                    {
                        done.Result.Dispose();
                    }
                    else
                    {
                        // Nobody waits for the failure any more, but it counts as seen.
                        _ = done.Exception;
                    }
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
            throw;
        }

        return task.GetAwaiter().GetResult();
    }
}
