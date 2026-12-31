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
        try
        {
            using ConnectionRace race = new(settings.Host, settings.Port);
            Socket socket = race.WaitForFirst(TimeSpan.FromSeconds(SecondsToConnect))
                ?? throw new DatabaseException($"The {product} server did not answer within {SecondsToConnect} seconds.");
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
