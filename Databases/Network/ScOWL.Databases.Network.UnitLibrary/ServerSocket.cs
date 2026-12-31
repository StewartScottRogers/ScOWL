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

    /// <summary>Reaches the server, within a time that is short enough to wait for.</summary>
    internal static Socket Connect(ConnectionSettings settings, string product)
    {
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(SecondsToConnect));
        try
        {
            Socket socket = ConnectToFirstAsync(settings, timeout.Token).GetAwaiter().GetResult();
            socket.NoDelay = true;
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
            return socket;
        }
        catch (SocketException exception)
        {
            // The exception's own message can name the server. This one says only what went wrong.
            throw new DatabaseException($"Cannot reach the {product} server: {new SocketException(exception.ErrorCode).Message}");
        }
        catch (OperationCanceledException)
        {
            throw new DatabaseException($"The {product} server did not answer within {SecondsToConnect} seconds.");
        }
    }

    // Tries every address at once. One after another, "localhost" takes Windows two seconds when only its second address answers.
    private static async Task<Socket> ConnectToFirstAsync(ConnectionSettings settings, CancellationToken cancellationToken)
    {
        IPAddress[] addresses = await Dns.GetHostAddressesAsync(settings.Host, cancellationToken).ConfigureAwait(false);
        using CancellationTokenSource others = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        List<Task<Socket>> attempts = [.. addresses.Select(address => ConnectToAsync(address, settings.Port, others.Token))];
        while (attempts.Count > 1)
        {
            Task<Socket> finished = await Task.WhenAny(attempts).ConfigureAwait(false);
            attempts.Remove(finished);
            if (finished.IsCompletedSuccessfully)
            {
                await others.CancelAsync().ConfigureAwait(false);
                await CloseAsync(attempts).ConfigureAwait(false);
                return await finished.ConfigureAwait(false);
            }
        }

        return await attempts.Single().ConfigureAwait(false);
    }

    private static async Task<Socket> ConnectToAsync(IPAddress address, int port, CancellationToken cancellationToken)
    {
        Socket socket = new(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(new IPEndPoint(address, port), cancellationToken).ConfigureAwait(false);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    // An attempt can succeed just before it is cancelled.
    private static async Task CloseAsync(IEnumerable<Task<Socket>> attempts)
    {
        foreach (Task<Socket> attempt in attempts)
        {
            try
            {
                (await attempt.ConfigureAwait(false)).Dispose();
            }
            catch (Exception exception) when (exception is SocketException or OperationCanceledException)
            {
                // It did not connect, so there is nothing to close.
            }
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
    /// Watches for a cancellation, and then asks the server to stop. When it cannot be asked, this closes the connection
    /// instead, so that nobody waits for an answer that no longer matters.
    /// </summary>
    internal static Interruption StopWhenCancelled(Socket socket, Action askToStop, CancellationToken cancellationToken)
    {
        // Asking can mean to sign in once more, so it leaves the server some time.
        return new Interruption(AskOrClose, TimeSpan.FromSeconds(1), cancellationToken);

        void AskOrClose()
        {
            try
            {
                askToStop();
            }
            catch (Exception exception) when (exception is DatabaseException or IOException or SocketException or ObjectDisposedException)
            {
                Close(socket);
            }
        }
    }

    private static void Close(Socket socket)
    {
        try
        {
            socket.Shutdown(SocketShutdown.Both);
        }
        catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
        {
            // It is closed already.
        }
    }
}
