using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Network;

/// <summary>Reaches a server and encrypts what is sent to it.</summary>
internal static class ServerSocket
{
    /// <summary>How long to wait for a server that does not answer.</summary>
    internal const int SecondsToConnect = 15;

    /// <summary>How long a server that was told to stop may take, before the connection closes.</summary>
    internal const int SecondsToStop = 5;

    /// <summary>Reaches the server, within a time that is short enough to wait for.</summary>
    internal static Socket Connect(ConnectionSettings settings, string product, CancellationToken cancellationToken = default, int seconds = SecondsToConnect)
    {
        try
        {
            using ConnectionRace race = new(settings.Host, settings.Port);
            Socket socket = race.WaitForFirst(TimeSpan.FromSeconds(seconds), cancellationToken)
                ?? throw new DatabaseException($"The {product} server did not answer within {seconds} seconds.");
            socket.NoDelay = true;
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
            return socket;
        }
        catch (SocketException exception)
        {
            // The exception's own message can name the server. This one says only what went wrong.
            throw new DatabaseException($"Cannot reach the {product} server: {new SocketException(exception.ErrorCode).Message}");
        }
    }

    /// <summary>Encrypts everything from here on, once the server has agreed to.</summary>
    internal static SslStream Encrypt(Stream stream, ConnectionSettings settings)
    {
        bool mustBeValid = settings.Encryption == Encryption.VerifyFull;
        SslStream encrypted = new(stream, leaveInnerStreamOpen: false, (_, _, _, errors) => !mustBeValid || errors == SslPolicyErrors.None);
        try
        {
            encrypted.AuthenticateAsClient(settings.Host);
            return encrypted;
        }
        catch (Exception exception) when (exception is AuthenticationException or IOException)
        {
            encrypted.Dispose();
            throw new DatabaseException(
                mustBeValid
                    ? "The server's certificate is not valid for this server, or not from an authority that this computer trusts."
                    : "The server and this computer could not agree on how to encrypt.",
                exception);
        }
    }

    /// <summary>Tells whether nobody but the right server can read what is sent. Only then may a password go out as it is.</summary>
    internal static bool IsServerKnown(Socket socket, bool isEncrypted, ConnectionSettings settings) =>
        IPAddress.IsLoopback(((IPEndPoint)socket.RemoteEndPoint!).Address) || (isEncrypted && settings.Encryption == Encryption.VerifyFull);

    /// <summary>
    /// Closes the connection once it is cancelled and the patience is over, unless the result is disposed first. This
    /// ends every wait for a server that does not answer, whatever it was asked.
    /// </summary>
    internal static IDisposable CloseWhenCancelled(Socket socket, TimeSpan patience, CancellationToken cancellationToken) =>
        new Closing(socket, patience, cancellationToken);

    /// <summary>
    /// Watches for a cancellation, and then asks the server to stop. When it cannot be asked, or does not stop in
    /// <see cref="SecondsToStop"/> seconds, this closes the connection instead, so that nobody waits for an answer that no
    /// longer matters. The server may go on with the question.
    /// </summary>
    internal static Interruption StopWhenCancelled(Socket socket, Action askToStop, CancellationToken cancellationToken)
    {
        // Asking can mean to sign in once more, so it leaves the server some time.
        long? asked = null;
        return new Interruption(AskOrClose, TimeSpan.FromSeconds(1), cancellationToken);

        void AskOrClose()
        {
            // A request to stop can get no reply, and a server can take it and answer nothing more.
            asked ??= Environment.TickCount64;
            if (Environment.TickCount64 - asked >= SecondsToStop * 1_000)
            {
                socket.Dispose();
                return;
            }

            try
            {
                askToStop();
            }
            catch (Exception exception) when (exception is DatabaseException or IOException or SocketException or ObjectDisposedException)
            {
                // Only closing ends a receive that already waits on every system. On Windows, shutting down does not.
                // The thread that waits gets an IOException, and closing twice does no harm.
                socket.Dispose();
            }
        }
    }

    private sealed class Closing : IDisposable
    {
        // Never disposed, because the thread that waits on it can be late.
        private readonly ManualResetEventSlim _over = new();
        private readonly CancellationTokenRegistration _registration;

        internal Closing(Socket socket, TimeSpan patience, CancellationToken cancellationToken) =>
            _registration = cancellationToken.Register(() =>
            {
                if (patience == TimeSpan.Zero)
                {
                    socket.Dispose();
                    return;
                }

                // Whoever cancels must not have to wait.
                new Thread(() =>
                {
                    if (!_over.Wait(patience))
                    {
                        socket.Dispose();
                    }
                })
                { IsBackground = true, Name = "ScOWL closes a connection" }.Start();
            });

        public void Dispose()
        {
            _registration.Dispose();
            _over.Set();
        }
    }
}
