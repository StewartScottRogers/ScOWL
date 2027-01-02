using System.Globalization;

namespace ScOWL.Commands;

/// <summary>How long a question may take. It stops the database when the time is up, as Ctrl+C does.</summary>
internal sealed class TimeLimit : IDisposable
{
    internal const string Option = "--timeout";

    // Eleven days, which a timer can still count.
    private const int LongestSeconds = 1_000_000;

    private readonly CancellationTokenSource? _source;
    private readonly CancellationToken _outer;

    internal TimeLimit(int? seconds, CancellationToken outer)
    {
        _outer = outer;
        if (seconds is int limit)
        {
            _source = CancellationTokenSource.CreateLinkedTokenSource(outer);
            _source.CancelAfter(TimeSpan.FromSeconds(limit));
        }

        Message = $"the question took longer than {seconds} {(seconds == 1 ? "second" : "seconds")} and was stopped.";
    }

    /// <summary>Gets the token that ends when the time is up, or when the caller cancels.</summary>
    internal CancellationToken Token => _source?.Token ?? _outer;

    /// <summary>Gets a value indicating whether the time is up, and nobody else cancelled.</summary>
    internal bool HasPassed => _source is { IsCancellationRequested: true } && !_outer.IsCancellationRequested;

    /// <summary>Gets what to say when the time is up.</summary>
    internal string Message { get; }

    internal static int? Read(CommandOptions options)
    {
        string? text = options.Optional(Option);
        if (text is null)
        {
            return null;
        }

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds) && seconds is > 0 and <= LongestSeconds
            ? seconds
            : throw new UsageException($"{Option} needs a number of seconds from 1 to {LongestSeconds}, not '{text}'.");
    }

    public void Dispose() => _source?.Dispose();
}
