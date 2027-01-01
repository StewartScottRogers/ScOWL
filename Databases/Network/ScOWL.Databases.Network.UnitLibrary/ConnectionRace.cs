using System.Net;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;

namespace ScOWL.Databases.Network;

/// <summary>
/// Tries every address of a server at once, and keeps the first connection. One after another, "localhost" takes Windows
/// two seconds when only its second address answers.
/// </summary>
/// <remarks>
/// It uses threads of its own and plain, blocking calls. Asynchronous ones need a free thread in the shared pool, and so does
/// everything that is later received over a socket that connected with them. In a program that has none to spare, such as one
/// that opens many sessions at once, a server that answers then seems not to.
/// </remarks>
internal sealed class ConnectionRace : IDisposable
{
    private readonly object _gate = new();
    private readonly List<Socket> _attempts = [];
    private int _running;
    private bool _isOver;
    private Socket? _first;
    private Exception? _failure;

    internal ConnectionRace(string host, int port) => Start(() =>
    {
        foreach (IPAddress address in Dns.GetHostAddresses(host))
        {
            Start(() => ConnectTo(new IPEndPoint(address, port)));
        }
    });

    /// <summary>Gives the first connection, or nothing when the time is over. It throws when no address can be reached.</summary>
    internal Socket? WaitForFirst(TimeSpan patience, CancellationToken cancellationToken = default)
    {
        long end = Environment.TickCount64 + (long)patience.TotalMilliseconds;

        // Disposed after the lock is released, because the callback takes it too.
        using CancellationTokenRegistration registration = cancellationToken.Register(() =>
        {
            lock (_gate)
            {
                Monitor.PulseAll(_gate);
            }
        });
        lock (_gate)
        {
            while (_first is null && _running > 0)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    _isOver = true;
                    throw new OperationCanceledException(cancellationToken);
                }

                long left = end - Environment.TickCount64;
                if (left <= 0)
                {
                    // A connection that succeeds from here on is closed with the others.
                    _isOver = true;
                    return null;
                }

                _ = Monitor.Wait(_gate, TimeSpan.FromMilliseconds(left));
            }

            if (_first is null && _failure is not null)
            {
                ExceptionDispatchInfo.Throw(_failure);
            }

            _isOver = true;
            return _first;
        }
    }

    /// <summary>Gives up every attempt but the first that succeeded.</summary>
    public void Dispose()
    {
        Socket[] others;
        lock (_gate)
        {
            _isOver = true;
            others = [.. _attempts.Where(attempt => attempt != _first)];
        }

        foreach (Socket other in others)
        {
            other.Dispose();
        }
    }

    private void Start(Action work)
    {
        lock (_gate)
        {
            _running++;
        }

        new Thread(() => Run(work)) { IsBackground = true, Name = "ScOWL connects" }.Start();
    }

    // Whatever goes wrong here belongs to the thread that waits. Left alone, it would end the program.
    private void Run(Action work)
    {
        Exception? failure = null;
        try
        {
            work();
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        lock (_gate)
        {
            _failure = failure ?? _failure;
            _running--;
            Monitor.PulseAll(_gate);
        }
    }

    private void ConnectTo(IPEndPoint address)
    {
        Socket socket = new(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        lock (_gate)
        {
            if (_isOver)
            {
                socket.Dispose();
                return;
            }

            _attempts.Add(socket);
        }

        socket.Connect(address);
        lock (_gate)
        {
            if (!_isOver)
            {
                _first ??= socket;
            }
        }
    }
}
